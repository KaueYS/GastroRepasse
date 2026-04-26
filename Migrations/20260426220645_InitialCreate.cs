using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GastroRepasse.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ArquivosImportados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NomeArquivo = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImportadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RegistrosImportados = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArquivosImportados", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcedimentosClinica",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArquivoOrigem = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ArquivoImportadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AgendamentoId = table.Column<int>(type: "int", nullable: false),
                    NomePaciente = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TipoAtendimento = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Convenio = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataProcedimento = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Hora = table.Column<TimeSpan>(type: "time", nullable: true),
                    NumeroGuia = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Situacao = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Unidade = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProfissionalSolicitante = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CodigoProcedimento = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcedimentosClinica", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Pagamentos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArquivoOrigem = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IdentificadorPagamento = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ArquivoImportadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NomeOperadora = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NumeroGuia = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Conta = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CodigoBeneficiario = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NomePaciente = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataAtendimento = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CodigoProcedimento = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NomeProcedimento = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Funcao = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Honorario = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Glosa = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CodigoGlosa = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Total = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ValorInformado = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    LocalAtendimento = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProcedimentoClinicaId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pagamentos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pagamentos_ProcedimentosClinica_ProcedimentoClinicaId",
                        column: x => x.ProcedimentoClinicaId,
                        principalTable: "ProcedimentosClinica",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArquivosImportados_NomeArquivo",
                table: "ArquivosImportados",
                column: "NomeArquivo");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_ProcedimentoClinicaId",
                table: "Pagamentos",
                column: "ProcedimentoClinicaId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedimentosClinica_AgendamentoId",
                table: "ProcedimentosClinica",
                column: "AgendamentoId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArquivosImportados");

            migrationBuilder.DropTable(
                name: "Pagamentos");

            migrationBuilder.DropTable(
                name: "ProcedimentosClinica");
        }
    }
}
