using FinTrack.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Data;

/// <summary>
/// Junta do banco tudo que a projeção usa. Fica num lugar só porque três
/// telas leem os mesmos dados (Planejamento, Fluxo de caixa e Alertas) e
/// precisam mostrar os mesmos números.
/// </summary>
public static class PlanejamentoDados
{
    public class Dados
    {
        public EntradaPlanejamento Entrada { get; init; } = new();
        public List<Caixinha> Caixinhas { get; init; } = [];
        public List<PlanoLancamento> Lancamentos { get; init; } = [];
        public bool TemContaCorrente { get; init; }
    }

    public static async Task<Dados> CarregarAsync(FinTrackDbContext db, int idUser, DateTime hoje, int meses)
    {
        hoje = hoje.Date;
        var inicioMes = new DateTime(hoje.Year, hoje.Month, 1);

        // Salário, aluguel, assinaturas: o que se repete vem de Recorrentes.
        var recorrentes = await db.Recorrentes
            .Include(r => r.IdCategoriaNavigation)
            .Where(r => r.IdUser == idUser && r.Ativo)
            .ToListAsync();

        // Faturas: mesmo cálculo das páginas Cartões e Faturas, então os
        // valores batem com o que aparece lá (inclusive parcelas futuras).
        var faturasPluggy = await db.PluggyFaturas.Where(f => f.IdUser == idUser).ToListAsync();
        var transacoesCartao = await db.Transacoes
            .Include(t => t.IdCategoriaNavigation)
            .Where(t => t.IdUser == idUser && t.ContaTipo == "CREDIT")
            .ToListAsync();
        var pagamentos = await db.PluggyFaturaPagamentos.Where(p => p.IdUser == idUser).ToListAsync();
        var contas = await db.PluggyContas.Where(c => c.IdUser == idUser).ToListAsync();
        var limiteUsadoPorConta = contas
            .Where(c => c.Tipo == "CREDIT")
            .ToDictionary(c => c.ContaPluggyId, c => c.Saldo);
        var faturas = FaturaCalculadora.Calcular(faturasPluggy, transacoesCartao, pagamentos, hoje, limiteUsadoPorConta);

        // Ponto de partida: dinheiro nas contas correntes na última sincronização.
        var correntes = contas.Where(c => c.Tipo == "BANK").ToList();

        var teto = await db.PlanejamentoConfigs
            .Where(c => c.IdUser == idUser)
            .Select(c => c.TetoGastosMensal)
            .FirstOrDefaultAsync();

        var lancamentos = await db.PlanoLancamentos
            .Where(l => l.IdUser == idUser && l.Mes >= inicioMes)
            .OrderBy(l => l.Mes)
            .ThenBy(l => l.Descricao)
            .ToListAsync();

        var caixinhas = await db.Caixinhas
            .Where(c => c.IdUser == idUser && c.Ativa)
            .OrderBy(c => c.Nome)
            .ToListAsync();

        return new Dados
        {
            Caixinhas = caixinhas,
            Lancamentos = lancamentos,
            TemContaCorrente = correntes.Count > 0,
            Entrada = new EntradaPlanejamento
            {
                Hoje = hoje,
                Meses = meses,
                SaldoInicial = correntes.Sum(c => c.Saldo),
                TetoGastosMensal = teto,
                Recorrentes = recorrentes
                    .Select(r => new RecorrentePlano(r.Descricao, r.Valor, r.IdCategoriaNavigation.Tipo, r.DiaVencimento))
                    .ToList(),
                Faturas = PlanejamentoCalculadora.FaturasEmAberto(faturas),
                Lancamentos = lancamentos
                    .Select(l => new LancamentoPlano(l.Mes, l.Descricao, l.Valor, l.Despesa))
                    .ToList(),
                Caixinhas = caixinhas
                    .Select(c => new CaixinhaPlano(c.Id, c.Nome, c.SaldoAtual, c.AporteMensal, c.ValorMeta, c.DataAlvo))
                    .ToList()
            }
        };
    }
}
