namespace FinTrack.Data;

/// <summary>Um movimento num dia: positivo entra, negativo sai.</summary>
public record MovimentoFluxo(string Descricao, decimal Valor, string Tipo);

public class DiaFluxo
{
    public DateTime Data { get; init; }
    public List<MovimentoFluxo> Movimentos { get; } = [];

    /// <summary>Parte do teto de gastos que cai nesse dia (teto do mês ÷ dias do mês).</summary>
    public decimal GastoDoDia { get; set; }

    public decimal Entradas => Movimentos.Where(m => m.Valor > 0).Sum(m => m.Valor);
    public decimal Saidas => -Movimentos.Where(m => m.Valor < 0).Sum(m => m.Valor) + GastoDoDia;

    /// <summary>Saldo em conta no fim do dia.</summary>
    public decimal Saldo { get; set; }
}

public class ResultadoFluxo
{
    public List<DiaFluxo> Dias { get; } = [];
    public DiaFluxo? MenorSaldo => Dias.MinBy(d => d.Saldo);
    public DiaFluxo? PrimeiroNegativo => Dias.FirstOrDefault(d => d.Saldo < 0);
}

/// <summary>
/// Fluxo de caixa dia a dia, com as mesmas entradas da
/// <see cref="PlanejamentoCalculadora"/>: no fim de cada mês o saldo bate com
/// o "saldo no fim" do Planejamento (a menos de centavos de arredondamento).
///
/// Onde cada coisa cai:
///   recorrente           -> no dia do vencimento (dia 31 vira o último dia do mês)
///   fatura               -> no dia do vencimento; vencida e não paga, hoje
///   lançamento planejado -> no dia 1 do mês (hoje, se for o mês atual)
///   aporte em caixinha   -> no dia 1 do mês (hoje, se for o mês atual)
///   teto de gastos       -> dividido igualmente pelos dias do mês
///
/// Lançamento planejado e aporte não têm dia cadastrado; o dia 1 é o ponto
/// mais cauteloso, porque tira o dinheiro antes do salário.
/// </summary>
public static class FluxoCaixaCalculadora
{
    public static ResultadoFluxo Calcular(EntradaPlanejamento e, int dias)
    {
        dias = Math.Clamp(dias, 1, 366);
        var hoje = e.Hoje.Date;
        var mes0 = new DateTime(hoje.Year, hoje.Month, 1);
        var fim = hoje.AddDays(dias - 1);
        var resultado = new ResultadoFluxo();

        var porDia = new Dictionary<DateTime, DiaFluxo>();
        for (var d = hoje; d <= fim; d = d.AddDays(1))
        {
            var dia = new DiaFluxo { Data = d };
            dia.GastoDoDia = e.TetoGastosMensal / DateTime.DaysInMonth(d.Year, d.Month);
            porDia[d] = dia;
            resultado.Dias.Add(dia);
        }

        void Lancar(DateTime data, string descricao, decimal valor, string tipo)
        {
            if (data < hoje) data = hoje;
            if (porDia.TryGetValue(data.Date, out var dia))
                dia.Movimentos.Add(new MovimentoFluxo(descricao, valor, tipo));
        }

        var saldoCaixinha = e.Caixinhas.ToDictionary(c => c.Id, c => c.SaldoAtual);

        for (var mes = mes0; mes <= fim; mes = mes.AddMonths(1))
        {
            var diasNoMes = DateTime.DaysInMonth(mes.Year, mes.Month);

            foreach (var r in e.Recorrentes.Where(r => r.Valor > 0))
            {
                var data = new DateTime(mes.Year, mes.Month, Math.Min(Math.Max(r.DiaVencimento, 1), diasNoMes));
                if (data < hoje) continue; // já está no saldo de hoje
                Lancar(data, r.Descricao, r.Despesa ? -r.Valor : r.Valor, r.Despesa ? "Fixa" : "Entrada");
            }

            foreach (var l in e.Lancamentos.Where(l => l.Valor > 0 && l.Mes.Year == mes.Year && l.Mes.Month == mes.Month))
                Lancar(mes, l.Descricao, l.Despesa ? -l.Valor : l.Valor, l.Despesa ? "Planejada" : "Entrada");

            foreach (var c in e.Caixinhas)
            {
                var aporte = c.AporteMensal;
                if (c.ValorMeta is { } meta)
                    aporte = Math.Min(aporte, Math.Max(0, meta - saldoCaixinha[c.Id]));
                if (aporte <= 0) continue;

                saldoCaixinha[c.Id] += aporte;
                Lancar(mes, $"Caixinha {c.Nome}", -aporte, "Caixinha");
            }
        }

        foreach (var f in e.Faturas.Where(f => f.Valor > 0))
        {
            var vencida = f.Vencimento.Date < hoje;
            Lancar(f.Vencimento, $"Fatura {f.Conta}{(vencida ? $" (venceu {f.Vencimento:dd/MM})" : "")}", -f.Valor, "Fatura");
        }

        var saldo = e.SaldoInicial;
        foreach (var dia in resultado.Dias)
        {
            saldo += dia.Entradas - dia.Saidas;
            dia.Saldo = saldo;
        }

        return resultado;
    }
}
