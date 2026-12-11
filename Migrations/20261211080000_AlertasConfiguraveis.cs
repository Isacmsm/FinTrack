using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Migrations
{
    /// <summary>
    /// Limites dos alertas definidos pelo usuário (antes eram constantes na
    /// página). Sem linha pro usuário, a página usa os mesmos valores padrão.
    /// </summary>
    public partial class AlertasConfiguraveis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AlertaConfig",
                columns: table => new
                {
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    MinimoComprasMesmoComercio = table.Column<int>(type: "int", nullable: false),
                    PercentualAcimaDaMedia = table.Column<int>(type: "int", nullable: false),
                    MesesParaMedia = table.Column<int>(type: "int", nullable: false),
                    PercentualOrcamento = table.Column<int>(type: "int", nullable: false),
                    DiasAvisoFatura = table.Column<int>(type: "int", nullable: false),
                    SaldoMinimo = table.Column<decimal>(type: "money", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertaConfig", x => x.IdUser);
                    table.ForeignKey(
                        name: "FK_AlertaConfig_Usuario",
                        column: x => x.IdUser,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AlertaConfig");
        }
    }
}
