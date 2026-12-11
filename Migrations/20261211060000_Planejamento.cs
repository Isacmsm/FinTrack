using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Migrations
{
    /// <summary>
    /// Planejamento de meses futuros: caixinhas (dinheiro separado com meta e
    /// aporte mensal), entradas/saídas previstas pra um mês só e o teto de
    /// gastos mensal de cada usuário.
    /// </summary>
    public partial class Planejamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Caixinha",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    Nome = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    SaldoAtual = table.Column<decimal>(type: "money", nullable: false),
                    AporteMensal = table.Column<decimal>(type: "money", nullable: false),
                    ValorMeta = table.Column<decimal>(type: "money", nullable: true),
                    DataAlvo = table.Column<DateTime>(type: "date", nullable: true),
                    Ativa = table.Column<bool>(type: "bit", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Caixinha", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Caixinha_Usuario",
                        column: x => x.IdUser,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanejamentoConfig",
                columns: table => new
                {
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    TetoGastosMensal = table.Column<decimal>(type: "money", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanejamentoConfig", x => x.IdUser);
                    table.ForeignKey(
                        name: "FK_PlanejamentoConfig_Usuario",
                        column: x => x.IdUser,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanoLancamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    Mes = table.Column<DateTime>(type: "date", nullable: false),
                    Descricao = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false),
                    Valor = table.Column<decimal>(type: "money", nullable: false),
                    Despesa = table.Column<bool>(type: "bit", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanoLancamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanoLancamento_Usuario",
                        column: x => x.IdUser,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Caixinha_IdUser",
                table: "Caixinha",
                column: "IdUser");

            migrationBuilder.CreateIndex(
                name: "IX_PlanoLancamento_IdUser_Mes",
                table: "PlanoLancamento",
                columns: new[] { "IdUser", "Mes" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Caixinha");
            migrationBuilder.DropTable(name: "PlanejamentoConfig");
            migrationBuilder.DropTable(name: "PlanoLancamento");
        }
    }
}
