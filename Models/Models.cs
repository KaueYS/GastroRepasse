using System.ComponentModel.DataAnnotations;

namespace GastroRepasse.Models;

// ─── Clínica ───────────────────────────────────────────────────────────────

public class ProcedimentoClinica
{
    public int Id { get; set; }

    [Required] public string ArquivoOrigem { get; set; } = "";
    public DateTime ArquivoImportadoEm { get; set; } = DateTime.UtcNow;

    public int AgendamentoId { get; set; }
    [Required] public string NomePaciente { get; set; } = "";
    [Required] public string TipoAtendimento { get; set; } = "";   // CONSULTA | EXAMES/PROCEDIMENTOS
    [Required] public string Convenio { get; set; } = "";
    public DateTime DataProcedimento { get; set; }
    public TimeSpan? Hora { get; set; }
    public string? NumeroGuia { get; set; }
    public string? Situacao { get; set; }
    public string? Unidade { get; set; }
    public string? ProfissionalSolicitante { get; set; }
    public string? CodigoProcedimento { get; set; }

    // chave de deduplicação: AgendamentoId é único por registro
    public ICollection<Pagamento> Pagamentos { get; set; } = new List<Pagamento>();
}

// ─── Operadora ─────────────────────────────────────────────────────────────

public class Pagamento
{
    public int Id { get; set; }

    [Required] public string ArquivoOrigem { get; set; } = "";
    public string? IdentificadorPagamento { get; set; }   // linha "IDENTIFICADOR PAGAMENTO:"
    public DateTime ArquivoImportadoEm { get; set; } = DateTime.UtcNow;
    public string? NomeOperadora { get; set; }

    // dados do registro
    public string? NumeroGuia { get; set; }
    public string? Conta { get; set; }
    public string? CodigoBeneficiario { get; set; }
    [Required] public string NomePaciente { get; set; } = "";
    public DateTime DataAtendimento { get; set; }
    public string? CodigoProcedimento { get; set; }
    [Required] public string NomeProcedimento { get; set; } = "";
    public string? Funcao { get; set; }
    public decimal Honorario { get; set; }
    public decimal Glosa { get; set; }
    public string? CodigoGlosa { get; set; }
    public decimal Total { get; set; }
    public decimal? ValorInformado { get; set; }
    public string? LocalAtendimento { get; set; }

    // vínculo com a clínica (nullable — pode não encontrar match)
    public int? ProcedimentoClinicaId { get; set; }
    public ProcedimentoClinica? ProcedimentoClinica { get; set; }

    public bool TemGlosa => Glosa > 0 || (!string.IsNullOrWhiteSpace(CodigoGlosa) && CodigoGlosa != "0");
}

// ─── Arquivo importado (histórico) ────────────────────────────────────────

public class ArquivoImportado
{
    public int Id { get; set; }
    [Required] public string NomeArquivo { get; set; } = "";
    public string? Hash { get; set; }
    public DateTime ImportadoEm { get; set; } = DateTime.UtcNow;
    public string? Tipo { get; set; }   // CLINICA_CONSULTAS | CLINICA_EXAMES | OPERADORA
    public int RegistrosImportados { get; set; }
}

// ─── ViewModels ────────────────────────────────────────────────────────────

public class DashboardViewModel
{
    public int TotalProcedimentosClinica { get; set; }
    public int TotalPagamentosOperadora { get; set; }
    public decimal TotalHonorarioRecebido { get; set; }
    public decimal TotalGlosas { get; set; }
    public int TotalComGlosa { get; set; }
    public int TotalNaoPagosApos60Dias { get; set; }
    public decimal ValorNaoPagosApos60Dias { get; set; }
    public List<NaoPagoViewModel> NaoPagos60Dias { get; set; } = new();
    public List<GlosaViewModel> ComGlosa { get; set; } = new();
    public List<ResumoConvenioViewModel> ResumoConvenios { get; set; } = new();
    public List<ArquivoImportado> UltimosArquivos { get; set; } = new();
}

public class NaoPagoViewModel
{
    public int ProcedimentoId { get; set; }
    public string NomePaciente { get; set; } = "";
    public string Convenio { get; set; } = "";
    public DateTime DataProcedimento { get; set; }
    public string TipoAtendimento { get; set; } = "";
    public string? NumeroGuia { get; set; }
    public int DiasSemPagamento { get; set; }
}

public class GlosaViewModel
{
    public int PagamentoId { get; set; }
    public string NomePaciente { get; set; } = "";
    public string? NomeOperadora { get; set; }
    public DateTime DataAtendimento { get; set; }
    public string NomeProcedimento { get; set; } = "";
    public decimal ValorGlosa { get; set; }
    public string? CodigoGlosa { get; set; }
    public string? NumeroGuia { get; set; }
}

public class ResumoConvenioViewModel
{
    public string Convenio { get; set; } = "";
    public int Total { get; set; }
    public int Pagos { get; set; }
    public int NaoPagos { get; set; }
    public decimal ValorTotal { get; set; }
}

public class ImportacaoResultado
{
    public bool Sucesso { get; set; }
    public string? Mensagem { get; set; }
    public int RegistrosImportados { get; set; }
    public int RegistrosDuplicados { get; set; }
    public List<string> Avisos { get; set; } = new();
}
