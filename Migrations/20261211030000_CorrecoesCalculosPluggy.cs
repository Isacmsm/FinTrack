using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Migrations
{
    /// <summary>
    /// Correções dos cálculos com dados da Pluggy:
    /// metadados que a importação precisa guardar (tipo e status da
    /// transação, data de lançamento na fatura, se a contraparte tem o mesmo
    /// CPF/CNPJ do titular), a marca de edição manual (que protege a linha do
    /// reprocessamento), o retrato do saldo de cada conta (limite usado do
    /// cartão) e três categorias de sistema novas, achadas pela Chave.
    /// </summary>
    public partial class CorrecoesCalculosPluggy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Chave",
                table: "Categoria",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EditadaManualmente",
                table: "Transacao",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "PluggyDataLancamento",
                table: "Transacao",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PluggyMesmaTitularidade",
                table: "Transacao",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PluggyStatus",
                table: "Transacao",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PluggyTipo",
                table: "Transacao",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PluggyConta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    ContaPluggyId = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    Nome = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    Tipo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    Saldo = table.Column<decimal>(type: "money", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluggyConta", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluggyConta_Usuario",
                        column: x => x.IdUser,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluggyConta_IdUser_ContaPluggyId",
                table: "PluggyConta",
                columns: new[] { "IdUser", "ContaPluggyId" },
                unique: true);

            // Sem Id fixo: Categoria é IDENTITY e o usuário pode já ter criado
            // categorias com os próximos números. O código acha cada uma pela
            // Chave. Tipo: 1 = despesa, 0 = receita.
            migrationBuilder.Sql(@"
INSERT INTO Categoria (Nome, Tipo, IdUser, EhMovimentacaoInterna, Chave)
SELECT 'Estornos e Reembolsos', 0, NULL, 0, 'estorno'
WHERE NOT EXISTS (SELECT 1 FROM Categoria WHERE Chave = 'estorno');

INSERT INTO Categoria (Nome, Tipo, IdUser, EhMovimentacaoInterna, Chave)
SELECT 'Transferência entre Contas - Saída', 1, NULL, 1, 'transferencia-propria-saida'
WHERE NOT EXISTS (SELECT 1 FROM Categoria WHERE Chave = 'transferencia-propria-saida');

INSERT INTO Categoria (Nome, Tipo, IdUser, EhMovimentacaoInterna, Chave)
SELECT 'Transferência entre Contas - Entrada', 0, NULL, 1, 'transferencia-propria-entrada'
WHERE NOT EXISTS (SELECT 1 FROM Categoria WHERE Chave = 'transferencia-propria-entrada');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Transação nessas categorias volta pra genérica do mesmo tipo
            // antes de apagar a categoria (a FK não deixaria apagar).
            migrationBuilder.Sql(@"
UPDATE t SET IdCategoria = CASE WHEN c.Tipo = 1 THEN 13 ELSE 4 END
FROM Transacao t JOIN Categoria c ON c.Id = t.IdCategoria
WHERE c.Chave IN ('estorno', 'transferencia-propria-saida', 'transferencia-propria-entrada');

DELETE FROM Categoria WHERE Chave IN ('estorno', 'transferencia-propria-saida', 'transferencia-propria-entrada');
");

            migrationBuilder.DropTable(
                name: "PluggyConta");

            migrationBuilder.DropColumn(name: "Chave", table: "Categoria");
            migrationBuilder.DropColumn(name: "EditadaManualmente", table: "Transacao");
            migrationBuilder.DropColumn(name: "PluggyDataLancamento", table: "Transacao");
            migrationBuilder.DropColumn(name: "PluggyMesmaTitularidade", table: "Transacao");
            migrationBuilder.DropColumn(name: "PluggyStatus", table: "Transacao");
            migrationBuilder.DropColumn(name: "PluggyTipo", table: "Transacao");
        }
    }
}
