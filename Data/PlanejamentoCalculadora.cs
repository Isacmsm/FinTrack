using System;
using System.Collections.Generic;
using System.Linq;

namespace FinTrack.Data;

/// <summary>Uma linha de um mês projetado: o que é e quanto.</summary>
public record ItemPlano(string Descricao, decimal Valor);

/// <summary>Recorrente ativo (salário, aluguel, assinatura...).</summary>
public record RecorrentePlano(string Descricao, decimal Valor, bool Despesa, int DiaVencimento);

/// <summary>O que ainda falta pagar de uma fatura de cartão, no mês em que vence.</summary>
public record FaturaPlano(string Conta, DateTime Vencimento, decimal Valor);

/// <summary>Entrada ou saída prevista só pra um mês (13º, IPVA, viagem...).</summary>
public record LancamentoPlano(DateTime Mes, string Descricao, decimal Valor, bool Despesa);

/// <summary>Caixinha com quanto já tem, quanto entra por mês e a meta.</summary>
public record CaixinhaPlano(int Id, string Nome, decimal SaldoAtual, decimal AporteMensal, decimal? ValorMeta, DateTime? DataAlvo);

public class EntradaPlanejamento
{
    public DateTime Hoje { get; init; }

    /// <summary>Quantos meses projetar, contando o mês atual.</summary>
    public int Meses { get; init; } = 6;

    /// <summary>Dinheiro em conta hoje (soma das contas correntes).</summary>
    public decimal SaldoInicial { get; init; }

    public decimal TetoGastosMensal { get; init; }

    public IReadOnlyList<RecorrentePlano> Recorrentes { get; init; } = [];
    public IReadOnlyList<FaturaPlano> Faturas { get; init; } = [];
    public IReadOnlyList<LancamentoPlano> Lancamentos { get; init; } = [];
    public IReadOnlyList<CaixinhaPlano> Caixinhas { get; init; } = [];
}

public class MesPlanejado
{
    /// <summary>Dia 1 do mês.</summary>
    public DateTime Mes { get; init; }

    /// <summary>Mês atual: só conta o que ainda vai acontecer a partir de hoje.</summary>
    public bool Parcial { get; init; }

    public List<ItemPlano> Entradas { get; } = [];
    public List<ItemPlano> Faturas { get; } = [];
    public List<ItemPlano> Fixas { get; } = [];
    public List<ItemPlano> Planejadas { get; } = [];
    public List<ItemPlano> Caixinhas { get; } = [];
    public decimal Teto { get; set; }

    public decimal TotalEntradas => Entradas.Sum(i => i.Valor);
    public decimal TotalFaturas => Faturas.Sum(i => i.Valor);
    public decimal TotalFixas => Fixas.Sum(i => i.Valor);
    public decimal TotalPlanejadas => Planejadas.Sum(i => i.Valor);
    public decimal TotalCaixinhas => Caixinhas.Sum(i => i.Valor);
    public decimal TotalSaidas => TotalFaturas + TotalFixas + TotalPlanejadas + TotalCaixinhas + Teto;

    /// <summary>O que sobra (ou falta, se negativo) no mês.</summary>
    public decimal Sobra => TotalEntradas - TotalSaidas;

    /// <summary>Saldo em conta no fim do mês: saldo de hoje + sobras até aqui.</summary>
    public decimal SaldoFinal { get; set; }
}

public class ProjecaoCaixinha
{
    public int Id { get; init; }
    public string Nome { get; init; } = "";
    public decimal SaldoAtual { get; init; }
    public decimal AporteMensal { get; init; }
    public decimal? ValorMeta { get; init; }
    public DateTime? DataAlvo { get; init; }

    /// <summary>Saldo no fim do último mês projetado.</summary>
    public decimal SaldoNoFim { get; set; }

    public bool MetaJaAtingida => ValorMeta is { } meta && SaldoAtual >= meta;

    /// <summary>Mês em que a meta é atingida guardando o aporte mensal (pode passar do período mostrado).</summary>
    public DateTime? MesAtingeMeta { get; set; }

    /// <summary>Quanto teria que guardar por mês pra chegar na meta até a data alvo.</summary>
    public decimal? AporteNecessario { get; set; }

    /// <summary>Com o aporte de hoje, chega até a data alvo?</summary>
    public bool? ChegaNoPrazo { get; set; }
}

public class ResultadoPlanejamento
{
    public List<MesPlanejado> Meses { get; } = [];
    public List<ProjecaoCaixinha> Caixinhas { get; } = [];
}

/// <summary>
/// Projeção mês a mês do dinheiro em conta. Cálculo puro: a página busca os
/// dados (recorrentes, faturas calculadas pela <see cref="FaturaCalculadora"/>,
/// lançamentos planejados e caixinhas) e esta classe só faz a conta.
///
/// Em cada mês:
///   entradas  = recorrentes de receita + entradas planejadas
///   saídas    = faturas que vencem no mês + recorrentes de despesa
///             + saídas planejadas + aportes nas caixinhas + teto de gastos
///   sobra     = entradas − saídas
///   saldo     = saldo do mês anterior (ou o de hoje) + sobra
///
/// O mês atual é parcial: recorrentes cujo dia já passou não entram (já
/// estão refletidos no saldo de hoje) e o teto é proporcional aos dias que
/// faltam. Fatura vencida e não paga entra no mês atual.
/// </summary>
public static class PlanejamentoCalculadora
{
    public static ResultadoPlanejamento Calcular(EntradaPlanejamento e)
    {
        var resultado = new ResultadoPlanejamento();
        var hoje = e.Hoje.Date;
        var mes0 = new DateTime(hoje.Year, hoje.Month, 1);
        var meses = Math.Clamp(e.Meses, 1, 36);

        var saldoCaixinha = e.Caixinhas.ToDictionary(c => c.Id, c => c.SaldoAtual);
        var saldo = e.SaldoInicial;

        for (var i = 0; i < meses; i++)
        {
            var mes = mes0.AddMonths(i);
            var parcial = i == 0;
            var diasNoMes = DateTime.DaysInMonth(mes.Year, mes.Month);
            var m = new MesPlanejado { Mes = mes, Parcial = parcial };

            foreach (var r in e.Recorrentes.Where(r => r.Valor > 0))
            {
                // Dia 31 num mês de 30 dias cai no último dia.
                var dia = Math.Min(Math.Max(r.DiaVencimento, 1), diasNoMes);
                if (parcial && dia < hoje.Day) continue;

                (r.Despesa ? m.Fixas : m.Entradas).Add(new ItemPlano(r.Descricao, r.Valor));
            }

            foreach (var f in e.Faturas.Where(f => f.Valor > 0))
            {
                var mesVencimento = new DateTime(f.Vencimento.Year, f.Vencimento.Month, 1);
                if (mesVencimento == mes)
                    m.Faturas.Add(new ItemPlano($"Fatura {f.Conta} (vence {f.Vencimento:dd/MM})", f.Valor));
                else if (parcial && mesVencimento < mes0)
                    m.Faturas.Add(new ItemPlano($"Fatura {f.Conta} (venceu {f.Vencimento:dd/MM})", f.Valor));
            }

            foreach (var l in e.Lancamentos.Where(l => l.Valor > 0 && l.Mes.Year == mes.Year && l.Mes.Month == mes.Month))
                (l.Despesa ? m.Planejadas : m.Entradas).Add(new ItemPlano(l.Descricao, l.Valor));

            foreach (var c in e.Caixinhas)
            {
                var aporte = c.AporteMensal;
                if (c.ValorMeta is { } meta)
                    aporte = Math.Min(aporte, Math.Max(0, meta - saldoCaixinha[c.Id]));
                if (aporte <= 0) continue;

                saldoCaixinha[c.Id] += aporte;
                m.Caixinhas.Add(new ItemPlano(c.Nome, aporte));
            }

            m.Teto = parcial
                ? Math.Round(e.TetoGastosMensal * (diasNoMes - hoje.Day + 1) / diasNoMes, 2)
                : e.TetoGastosMensal;

            saldo += m.Sobra;
            m.SaldoFinal = saldo;
            resultado.Meses.Add(m);
        }

        foreach (var c in e.Caixinhas)
        {
            var p = new ProjecaoCaixinha
            {
                Id = c.Id,
                Nome = c.Nome,
                SaldoAtual = c.SaldoAtual,
                AporteMensal = c.AporteMensal,
                ValorMeta = c.ValorMeta,
                DataAlvo = c.DataAlvo,
                SaldoNoFim = saldoCaixinha[c.Id]
            };

            if (c.ValorMeta is { } meta && c.SaldoAtual < meta)
            {
                var falta = meta - c.SaldoAtual;

                // O aporte do mês atual já conta, então com 1 mês de aporte a
                // meta é atingida no próprio mês atual.
                if (c.AporteMensal > 0)
                    p.MesAtingeMeta = mes0.AddMonths((int)Math.Ceiling(falta / c.AporteMensal) - 1);

                if (c.DataAlvo is { } alvo)
                {
                    var mesAlvo = new DateTime(alvo.Year, alvo.Month, 1);
                    var mesesAteAlvo = Math.Max(1, (mesAlvo.Year - mes0.Year) * 12 + mesAlvo.Month - mes0.Month + 1);
                    p.AporteNecessario = Math.Round(falta / mesesAteAlvo, 2, MidpointRounding.AwayFromZero);
                    p.ChegaNoPrazo = p.MesAtingeMeta is { } atinge && atinge <= mesAlvo;
                }
            }

            resultado.Caixinhas.Add(p);
        }

        return resultado;
    }

    /// <summary>
    /// O que cada fatura ainda vai cobrar. Fatura já quitada (inclusive fora
    /// da fatura) ou com crédito fica de fora.
    /// </summary>
    public static List<FaturaPlano> FaturasEmAberto(IEnumerable<FaturaResumo> faturas) =>
        faturas
            .Where(f => !f.QuitadaForaDaFatura && f.SaldoRestante > 0.005m)
            .Select(f => new FaturaPlano(f.ContaNome, f.DataVencimento, Math.Round(f.SaldoRestante, 2)))
            .ToList();
}
