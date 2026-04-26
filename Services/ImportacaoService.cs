using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using GastroRepasse.Data;
using GastroRepasse.Models;
using Microsoft.EntityFrameworkCore;

namespace GastroRepasse.Services;

public enum TipoArquivo { ClinicaConsultas, ClinicaExames, Operadora, Desconhecido }

public class ImportacaoService
{
    private readonly AppDbContext _db;
    private readonly ILogger<ImportacaoService> _logger;

    public ImportacaoService(AppDbContext db, ILogger<ImportacaoService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ── Hash para deduplicação de arquivo ─────────────────────────────────
    public static string ComputarHash(Stream stream)
    {
        stream.Position = 0;
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(stream);
        stream.Position = 0;
        return Convert.ToHexString(bytes);
    }

    public async Task<bool> ArquivoJaImportadoAsync(string nomeArquivo, string hash)
    {
        return await _db.ArquivosImportados
            .AnyAsync(a => a.NomeArquivo == nomeArquivo || a.Hash == hash);
    }

    // ── Entry point ────────────────────────────────────────────────────────
    public async Task<ImportacaoResultado> ImportarAsync(
        IFormFile file, TipoArquivo tipoForcado = TipoArquivo.Desconhecido)
    {
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        ms.Position = 0;

        var hash = ComputarHash(ms);
        var nomeArquivo = Path.GetFileName(file.FileName);

        if (await ArquivoJaImportadoAsync(nomeArquivo, hash))
        {
            return new ImportacaoResultado
            {
                Sucesso = false,
                Mensagem = $"Arquivo '{nomeArquivo}' já foi importado anteriormente.",
                RegistrosDuplicados = 1
            };
        }

        var ext = Path.GetExtension(nomeArquivo).ToLowerInvariant();
        ImportacaoResultado resultado;

        if (ext is ".xlsx" or ".xls")
        {
            resultado = await ImportarExcelAsync(ms, nomeArquivo, hash, tipoForcado);
        }
        else if (ext == ".csv")
        {
            resultado = await ImportarCsvAsync(ms, nomeArquivo, hash);
        }
        else if (ext == ".pdf")
        {
            resultado = new ImportacaoResultado
            {
                Sucesso = false,
                Mensagem = "PDFs serão suportados em breve. Por favor, exporte como CSV ou Excel."
            };
        }
        else
        {
            resultado = new ImportacaoResultado
            {
                Sucesso = false,
                Mensagem = $"Formato '{ext}' não suportado. Use .xlsx, .xls ou .csv."
            };
        }

        if (resultado.Sucesso)
        {
            _db.ArquivosImportados.Add(new ArquivoImportado
            {
                NomeArquivo = nomeArquivo,
                Hash = hash,
                ImportadoEm = DateTime.UtcNow,
                Tipo = tipoForcado.ToString(),
                RegistrosImportados = resultado.RegistrosImportados
            });
            await _db.SaveChangesAsync();
        }

        return resultado;
    }

    // ── Excel: detecta tipo pelo cabeçalho ───────────────────────────────
    private async Task<ImportacaoResultado> ImportarExcelAsync(
        MemoryStream ms, string nomeArquivo, string hash, TipoArquivo tipoForcado)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        using var reader = ExcelReaderFactory.CreateReader(ms);
        var dataset = reader.AsDataSet(new ExcelDataSetConfiguration
        {
            ConfigureDataTable = _ => new ExcelDataTableConfiguration { UseHeaderRow = false }
        });

        var sheet = dataset.Tables[0];
        if (sheet.Rows.Count < 2)
            return new ImportacaoResultado { Sucesso = false, Mensagem = "Arquivo Excel vazio ou sem dados." };

        // Linha 0 pode ser cabeçalho da clínica; linha 1 = colunas reais
        var headerRow = EncontrarLinhaHeader(sheet);
        if (headerRow < 0)
            return new ImportacaoResultado { Sucesso = false, Mensagem = "Não foi possível identificar o cabeçalho do arquivo." };

        var headers = ObterHeaders(sheet, headerRow);
        var tipo = tipoForcado == TipoArquivo.Desconhecido
            ? DetectarTipoClinica(headers, sheet, headerRow)
            : tipoForcado;

        return tipo == TipoArquivo.ClinicaConsultas || tipo == TipoArquivo.ClinicaExames
            ? await ImportarClinicaExcelAsync(sheet, headerRow, headers, nomeArquivo, tipo)
            : new ImportacaoResultado { Sucesso = false, Mensagem = "Excel de operadora não identificado. Use CSV da UNIMED." };
    }

    // ── CSV: detecta se é clínica ou operadora ────────────────────────────
    private async Task<ImportacaoResultado> ImportarCsvAsync(
        MemoryStream ms, string nomeArquivo, string hash)
    {
        ms.Position = 0;
        using var sr = new StreamReader(ms, Encoding.Latin1);
        var linhas = new List<string>();
        string? linha;
        while ((linha = await sr.ReadLineAsync()) != null)
            linhas.Add(linha);

        if (linhas.Count == 0)
            return new ImportacaoResultado { Sucesso = false, Mensagem = "Arquivo CSV vazio." };

        // Detectar se é operadora UNIMED (primeira linha: IDENTIFICADOR PAGAMENTO)
        if (linhas[0].StartsWith("IDENTIFICADOR PAGAMENTO", StringComparison.OrdinalIgnoreCase))
        {
            return await ImportarOperadoraCsvAsync(linhas, nomeArquivo);
        }

        // Tentar detectar clínica CSV (improvável mas suportado)
        return new ImportacaoResultado
        {
            Sucesso = false,
            Mensagem = "CSV não reconhecido como operadora. Verifique se é o arquivo analítico da UNIMED."
        };
    }

    // ── Importar Excel da Clínica ─────────────────────────────────────────
    private async Task<ImportacaoResultado> ImportarClinicaExcelAsync(
        DataTable sheet, int headerRow, Dictionary<string, int> headers,
        string nomeArquivo, TipoArquivo tipo)
    {
        var resultado = new ImportacaoResultado { Sucesso = true };
        var tipoStr = tipo == TipoArquivo.ClinicaConsultas ? "CONSULTA" : "EXAMES/PROCEDIMENTOS";

        for (int r = headerRow + 1; r < sheet.Rows.Count; r++)
        {
            var row = sheet.Rows[r];
            var idStr = CellStr(row, headers, "Id");
            if (string.IsNullOrWhiteSpace(idStr) || !int.TryParse(idStr, out int agendamentoId))
                continue;

            // Deduplicação: AgendamentoId único
            if (await _db.ProcedimentosClinica.AnyAsync(p => p.AgendamentoId == agendamentoId))
            {
                resultado.RegistrosDuplicados++;
                continue;
            }

            var dataProcedimento = ParseData(CellStr(row, headers, "Data"));
            if (dataProcedimento == null) continue;

            var proc = new ProcedimentoClinica
            {
                ArquivoOrigem = nomeArquivo,
                AgendamentoId = agendamentoId,
                NomePaciente = NormalizarNome(CellStr(row, headers, "Paciente")),
                TipoAtendimento = CellStr(row, headers, "Tipo Atendimento").IfEmpty(tipoStr),
                Convenio = CellStr(row, headers, "Convênio"),
                DataProcedimento = dataProcedimento.Value,
                Hora = ParseHora(CellStr(row, headers, "Hora")),
                NumeroGuia = CellStr(row, headers, "Número Guia").NullIfEmpty(),
                Situacao = CellStr(row, headers, "Situação").NullIfEmpty(),
                Unidade = CellStr(row, headers, "Unidade").NullIfEmpty(),
                ProfissionalSolicitante = CellStr(row, headers, "Profissional Solicitante").NullIfEmpty(),
            };

            _db.ProcedimentosClinica.Add(proc);
            resultado.RegistrosImportados++;
        }

        await _db.SaveChangesAsync();
        await VincularPagamentosAsync();
        return resultado;
    }

    // ── Importar CSV da Operadora (UNIMED analítico) ──────────────────────
    private async Task<ImportacaoResultado> ImportarOperadoraCsvAsync(
        List<string> linhas, string nomeArquivo)
    {
        var resultado = new ImportacaoResultado { Sucesso = true };

        // Linha 0: IDENTIFICADOR PAGAMENTO: XXXXXXXXXX
        var identificador = linhas[0].Split(':').LastOrDefault()?.Trim();

        // Verificar se o arquivo foi gerado completamente
        if (linhas.Any(l => l.Contains("processo de geração") || l.Contains("não foi finalizado")))
        {
            return new ImportacaoResultado
            {
                Sucesso = false,
                Mensagem = "Este demonstrativo ainda não foi finalizado pela operadora. Aguarde a data indicada e baixe novamente."
            };
        }

        // Linha 1: cabeçalhos (separador ;)
        if (linhas.Count < 3)
            return new ImportacaoResultado { Sucesso = false, Mensagem = "CSV muito curto." };

        var headerCols = SplitCsv(linhas[1]);
        var headerMap = headerCols
            .Select((h, i) => (h.Trim().ToUpperInvariant(), i))
            .Where(x => !string.IsNullOrWhiteSpace(x.Item1))
            .GroupBy(x => x.Item1)
            .ToDictionary(g => g.Key, g => g.First().i);

        // Detectar nome da operadora pelo nome do arquivo
        var nomeOperadora = DetectarOperadora(nomeArquivo);

        for (int i = 2; i < linhas.Count; i++)
        {
            var cols = SplitCsv(linhas[i]);
            if (cols.Length < 5) continue;

            var guia = CsvCol(cols, headerMap, "GUIA");
            if (string.IsNullOrWhiteSpace(guia)) continue;

            var nomePaciente = NormalizarNome(CsvCol(cols, headerMap, "BENEFICIARIO"));
            if (string.IsNullOrWhiteSpace(nomePaciente)) continue;

            var dataAtend = ParseData(CsvCol(cols, headerMap, "DATA ATENDIMENTO"));
            if (dataAtend == null) continue;

            var codProc = CsvCol(cols, headerMap, "CODIGO PROCEDIMENTO");
            var nomeProcedimento = CsvCol(cols, headerMap, "NOME PROCEDIMENTO");

            // Deduplicação: mesma guia + código procedimento + data
            if (await _db.Pagamentos.AnyAsync(p =>
                p.NumeroGuia == guia &&
                p.CodigoProcedimento == codProc &&
                p.DataAtendimento == dataAtend.Value &&
                p.NomePaciente == nomePaciente))
            {
                resultado.RegistrosDuplicados++;
                continue;
            }

            var glosa = ParseDecimal(CsvCol(cols, headerMap, "GLOSA"));
            var codGlosa = CsvCol(cols, headerMap, "COD_GLOSA").NullIfEmpty();

            var pagamento = new Pagamento
            {
                ArquivoOrigem = nomeArquivo,
                IdentificadorPagamento = identificador,
                NomeOperadora = nomeOperadora,
                NumeroGuia = guia,
                Conta = CsvCol(cols, headerMap, "CONTA").NullIfEmpty(),
                CodigoBeneficiario = CsvCol(cols, headerMap, "CODIGO").NullIfEmpty(),
                NomePaciente = nomePaciente,
                DataAtendimento = dataAtend.Value,
                CodigoProcedimento = codProc.NullIfEmpty(),
                NomeProcedimento = nomeProcedimento,
                Funcao = CsvCol(cols, headerMap, "FUNCAO").NullIfEmpty(),
                Honorario = ParseDecimal(CsvCol(cols, headerMap, "HONORARIO")),
                Glosa = glosa,
                CodigoGlosa = codGlosa,
                Total = ParseDecimal(CsvCol(cols, headerMap, "TOTAL")),
                ValorInformado = ParseDecimalNullable(CsvCol(cols, headerMap, "VALOR INFORMADO")),
                LocalAtendimento = CsvCol(cols, headerMap, "LOCAL ATENDIMENTO").NullIfEmpty(),
            };

            _db.Pagamentos.Add(pagamento);
            resultado.RegistrosImportados++;
        }

        await _db.SaveChangesAsync();
        await VincularPagamentosAsync();

        if (resultado.RegistrosImportados == 0 && resultado.RegistrosDuplicados == 0)
            resultado.Avisos.Add("Nenhum registro válido encontrado no arquivo.");

        return resultado;
    }

    // ── Vinculação automática pagamento ↔ clínica ─────────────────────────
    public async Task VincularPagamentosAsync()
    {
        var semVinculo = await _db.Pagamentos
            .Where(p => p.ProcedimentoClinicaId == null)
            .ToListAsync();

        foreach (var pag in semVinculo)
        {
            // Tentativa 1: por número de guia
            ProcedimentoClinica? match = null;
            if (!string.IsNullOrWhiteSpace(pag.NumeroGuia))
            {
                match = await _db.ProcedimentosClinica
                    .FirstOrDefaultAsync(c => c.NumeroGuia == pag.NumeroGuia);
            }

            // Tentativa 2: nome + data
            if (match == null)
            {
                var nomePag = NormalizarNome(pag.NomePaciente);
                match = await _db.ProcedimentosClinica
                    .FirstOrDefaultAsync(c =>
                        c.DataProcedimento.Date == pag.DataAtendimento.Date &&
                        c.NomePaciente == nomePag);
            }

            if (match != null)
                pag.ProcedimentoClinicaId = match.Id;
        }

        await _db.SaveChangesAsync();
    }

    // ── Helpers ────────────────────────────────────────────────────────────
    private static int EncontrarLinhaHeader(DataTable sheet)
    {
        for (int r = 0; r < Math.Min(5, sheet.Rows.Count); r++)
        {
            var row = sheet.Rows[r];
            var vals = Enumerable.Range(0, sheet.Columns.Count)
                .Select(c => row[c]?.ToString() ?? "")
                .ToList();
            if (vals.Any(v => v.Equals("Id", StringComparison.OrdinalIgnoreCase) ||
                               v.Equals("Paciente", StringComparison.OrdinalIgnoreCase)))
                return r;
        }
        return -1;
    }

    private static Dictionary<string, int> ObterHeaders(DataTable sheet, int headerRow)
    {
        var row = sheet.Rows[headerRow];
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int c = 0; c < sheet.Columns.Count; c++)
        {
            var key = row[c]?.ToString()?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(key) && !dict.ContainsKey(key))
                dict[key] = c;
        }
        return dict;
    }

    private static TipoArquivo DetectarTipoClinica(Dictionary<string, int> headers,
        DataTable sheet, int headerRow)
    {
        // Verificar primeira linha de dados para Tipo Atendimento
        if (headerRow + 1 < sheet.Rows.Count)
        {
            var dataRow = sheet.Rows[headerRow + 1];
            var tipoAtend = CellStr(dataRow, headers, "Tipo Atendimento").ToUpperInvariant();
            if (tipoAtend.Contains("EXAME") || tipoAtend.Contains("PROCEDIMENTO"))
                return TipoArquivo.ClinicaExames;
            if (tipoAtend.Contains("CONSULTA"))
                return TipoArquivo.ClinicaConsultas;
        }
        // Fallback: verificar nome do arquivo
        return TipoArquivo.ClinicaConsultas;
    }

    private static string DetectarOperadora(string nomeArquivo)
    {
        var n = nomeArquivo.ToUpperInvariant();
        if (n.Contains("UNIMED")) return "UNIMED";
        if (n.Contains("HAPVIDA")) return "HAPVIDA";
        if (n.Contains("AMIL")) return "AMIL";
        if (n.Contains("SULAMERICA") || n.Contains("SUL AMERICA")) return "SulAmérica";
        if (n.Contains("BRADESCO")) return "Bradesco Saúde";
        if (n.Contains("HOSPITALAR")) return "Hospitalar";
        if (n.Contains("ANALITICO") || n.Contains("ANALÍTICO")) return "UNIMED"; // padrão dos CSVs
        return "Operadora";
    }

    private static string CellStr(DataRow row, Dictionary<string, int> headers, string col)
    {
        if (!headers.TryGetValue(col, out var idx)) return "";
        if (idx >= row.Table.Columns.Count) return "";
        return row[idx]?.ToString()?.Trim() ?? "";
    }

    private static string[] SplitCsv(string line) => line.Split(';');

    private static string CsvCol(string[] cols, Dictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var idx) || idx >= cols.Length) return "";
        return cols[idx].Trim();
    }

    private static DateTime? ParseData(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        // formatos: dd/MM/yyyy, dd/MM/yy, yyyy-MM-dd (do Excel)
        string[] fmts = { "dd/MM/yyyy", "dd/MM/yy", "yyyy-MM-dd", "d/M/yyyy", "d/M/yy" };
        if (DateTime.TryParseExact(s, fmts, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var d)) return d;
        if (DateTime.TryParse(s, out var d2)) return d2;
        return null;
    }

    private static TimeSpan? ParseHora(string s)
    {
        if (TimeSpan.TryParse(s, out var t)) return t;
        return null;
    }

    private static decimal ParseDecimal(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        s = s.Replace(".", "").Replace(",", ".");
        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    private static decimal? ParseDecimalNullable(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        return ParseDecimal(s) is var v and > 0 ? v : (decimal?)null;
    }

    private static string NormalizarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome)) return "";
        return Regex.Replace(nome.Trim().ToUpperInvariant(), @"\s+", " ");
    }
}

public static class StringExtensions
{
    public static string IfEmpty(this string s, string fallback)
        => string.IsNullOrWhiteSpace(s) ? fallback : s;

    public static string? NullIfEmpty(this string s)
        => string.IsNullOrWhiteSpace(s) ? null : s;
}
