using GastroRepasse.Data;
using GastroRepasse.Models;
using GastroRepasse.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GastroRepasse.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    private readonly ImportacaoService _importacao;

    public HomeController(AppDbContext db, ImportacaoService importacao)
    {
        _db = db;
        _importacao = importacao;
    }

    public async Task<IActionResult> Index()
    {
        var hoje = DateTime.Today;
        var limite60 = hoje.AddDays(-60);

        var procedimentos = await _db.ProcedimentosClinica
            .Include(p => p.Pagamentos)
            .ToListAsync();

        var pagamentos = await _db.Pagamentos.ToListAsync();
        var arquivos = await _db.ArquivosImportados
            .OrderByDescending(a => a.ImportadoEm)
            .Take(10)
            .ToListAsync();

        // Não pagos após 60 dias: procedimentos sem pagamento vinculado após 60 dias
        var naoPagos = procedimentos
            .Where(p => !p.Pagamentos.Any() && p.DataProcedimento <= limite60)
            .Select(p => new NaoPagoViewModel
            {
                ProcedimentoId = p.Id,
                NomePaciente = p.NomePaciente,
                Convenio = p.Convenio,
                DataProcedimento = p.DataProcedimento,
                TipoAtendimento = p.TipoAtendimento,
                NumeroGuia = p.NumeroGuia,
                DiasSemPagamento = (hoje - p.DataProcedimento).Days
            })
            .OrderByDescending(x => x.DiasSemPagamento)
            .ToList();

        // Com glosa
        var comGlosa = pagamentos
            .Where(p => p.TemGlosa)
            .Select(p => new GlosaViewModel
            {
                PagamentoId = p.Id,
                NomePaciente = p.NomePaciente,
                NomeOperadora = p.NomeOperadora,
                DataAtendimento = p.DataAtendimento,
                NomeProcedimento = p.NomeProcedimento,
                ValorGlosa = p.Glosa,
                CodigoGlosa = p.CodigoGlosa,
                NumeroGuia = p.NumeroGuia
            })
            .OrderByDescending(x => x.ValorGlosa)
            .ToList();

        // Resumo por convênio
        var resumo = procedimentos
            .GroupBy(p => p.Convenio)
            .Select(g => new ResumoConvenioViewModel
            {
                Convenio = g.Key,
                Total = g.Count(),
                Pagos = g.Count(p => p.Pagamentos.Any()),
                NaoPagos = g.Count(p => !p.Pagamentos.Any()),
                ValorTotal = g.SelectMany(p => p.Pagamentos).Sum(pg => pg.Total)
            })
            .OrderByDescending(x => x.Total)
            .ToList();

        var vm = new DashboardViewModel
        {
            TotalProcedimentosClinica = procedimentos.Count,
            TotalPagamentosOperadora = pagamentos.Count,
            TotalHonorarioRecebido = pagamentos.Sum(p => p.Total),
            TotalGlosas = pagamentos.Sum(p => p.Glosa),
            TotalComGlosa = comGlosa.Count,
            TotalNaoPagosApos60Dias = naoPagos.Count,
            ValorNaoPagosApos60Dias = procedimentos
                .Where(p => !p.Pagamentos.Any() && p.DataProcedimento <= limite60)
                .SelectMany(p => p.Pagamentos).Sum(pg => pg.Total),
            NaoPagos60Dias = naoPagos,
            ComGlosa = comGlosa,
            ResumoConvenios = resumo,
            UltimosArquivos = arquivos
        };

        return View(vm);
    }
}

// ─── Importação ────────────────────────────────────────────────────────────

public class ImportacaoController : Controller
{
    private readonly ImportacaoService _importacao;

    public ImportacaoController(ImportacaoService importacao)
    {
        _importacao = importacao;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Upload(List<IFormFile> arquivos, string tipoClinica = "auto")
    {
        var resultados = new List<(string Nome, ImportacaoResultado Resultado)>();

        foreach (var file in arquivos)
        {
            if (file.Length == 0) continue;

            var tipo = tipoClinica switch
            {
                "consultas" => TipoArquivo.ClinicaConsultas,
                "exames" => TipoArquivo.ClinicaExames,
                _ => TipoArquivo.Desconhecido
            };

            var resultado = await _importacao.ImportarAsync(file, tipo);
            resultados.Add((file.FileName, resultado));
        }

        TempData["Resultados"] = System.Text.Json.JsonSerializer.Serialize(resultados
            .Select(r => new { r.Nome, r.Resultado.Sucesso, r.Resultado.Mensagem, r.Resultado.RegistrosImportados, r.Resultado.RegistrosDuplicados })
            .ToList());

        return RedirectToAction("Resultado");
    }

    public IActionResult Resultado()
    {
        if (TempData["Resultados"] is string json)
        {
            ViewBag.Resultados = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(json);
        }
        return View();
    }
}

// ─── Procedimentos ─────────────────────────────────────────────────────────

public class ProcedimentosController : Controller
{
    private readonly AppDbContext _db;

    public ProcedimentosController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? convenio, string? tipo, string? busca, int page = 1)
    {
        var q = _db.ProcedimentosClinica.Include(p => p.Pagamentos).AsQueryable();

        if (!string.IsNullOrWhiteSpace(convenio))
            q = q.Where(p => p.Convenio == convenio);
        if (!string.IsNullOrWhiteSpace(tipo))
            q = q.Where(p => p.TipoAtendimento.Contains(tipo));
        if (!string.IsNullOrWhiteSpace(busca))
            q = q.Where(p => p.NomePaciente.Contains(busca.ToUpperInvariant()) ||
                              p.NumeroGuia!.Contains(busca));

        var total = await q.CountAsync();
        var pageSize = 30;
        var items = await q.OrderByDescending(p => p.DataProcedimento)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var convenios = await _db.ProcedimentosClinica.Select(p => p.Convenio).Distinct().ToListAsync();

        ViewBag.Convenios = convenios;
        ViewBag.FiltroConvenio = convenio;
        ViewBag.FiltroTipo = tipo;
        ViewBag.Busca = busca;
        ViewBag.TotalPaginas = (int)Math.Ceiling(total / (double)pageSize);
        ViewBag.PaginaAtual = page;
        ViewBag.Total = total;

        return View(items);
    }

    public async Task<IActionResult> Detalhes(int id)
    {
        var proc = await _db.ProcedimentosClinica
            .Include(p => p.Pagamentos)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (proc == null) return NotFound();
        return View(proc);
    }
}

// ─── Pagamentos ────────────────────────────────────────────────────────────

public class PagamentosController : Controller
{
    private readonly AppDbContext _db;

    public PagamentosController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? operadora, bool? soGlosas, string? busca, int page = 1)
    {
        var q = _db.Pagamentos.Include(p => p.ProcedimentoClinica).AsQueryable();

        if (!string.IsNullOrWhiteSpace(operadora))
            q = q.Where(p => p.NomeOperadora == operadora);
        if (soGlosas == true)
            q = q.Where(p => p.Glosa > 0 || p.CodigoGlosa != null && p.CodigoGlosa != "");
        if (!string.IsNullOrWhiteSpace(busca))
            q = q.Where(p => p.NomePaciente.Contains(busca.ToUpperInvariant()) ||
                              p.NumeroGuia!.Contains(busca));

        var total = await q.CountAsync();
        var pageSize = 30;
        var items = await q.OrderByDescending(p => p.DataAtendimento)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var operadoras = await _db.Pagamentos.Select(p => p.NomeOperadora).Distinct().ToListAsync();

        ViewBag.Operadoras = operadoras;
        ViewBag.FiltroOperadora = operadora;
        ViewBag.SoGlosas = soGlosas;
        ViewBag.Busca = busca;
        ViewBag.TotalPaginas = (int)Math.Ceiling(total / (double)pageSize);
        ViewBag.PaginaAtual = page;
        ViewBag.Total = total;

        return View(items);
    }
}

// ─── Recursos (não pagos + glosas) ────────────────────────────────────────

public class RecursosController : Controller
{
    private readonly AppDbContext _db;

    public RecursosController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var hoje = DateTime.Today;
        var limite60 = hoje.AddDays(-60);

        var naoPagos = await _db.ProcedimentosClinica
            .Include(p => p.Pagamentos)
            .Where(p => !p.Pagamentos.Any() && p.DataProcedimento <= limite60)
            .OrderByDescending(p => p.DataProcedimento)
            .ToListAsync();

        var glosas = await _db.Pagamentos
            .Where(p => p.Glosa > 0 || (p.CodigoGlosa != null && p.CodigoGlosa != ""))
            .Include(p => p.ProcedimentoClinica)
            .OrderByDescending(p => p.Glosa)
            .ToListAsync();

        ViewBag.NaoPagos = naoPagos;
        ViewBag.Glosas = glosas;
        ViewBag.Hoje = hoje;

        return View();
    }
}
