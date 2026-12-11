using FinTrack.Data;

namespace FinTrack.Tests;

public class FluxoCaixaTests
{
    private static readonly DateTime Hoje = new(2026, 12, 11);

    private static EntradaPlanejamento Entrada() => new()
    {
        Hoje = Hoje,
        Meses = 3,
        SaldoInicial = 2000m,
        TetoGastosMensal = 620m,
        Recorrentes =
        [
            new("Salário", 4000m, false, 5),
            new("Aluguel", 1000m, true, 10),
            new("Internet", 100m, true, 31),
        ],
        Faturas =
        [
            new("Cartão A", new DateTime(2026, 12, 2), 50m),   // vencida
            new("Cartão A", new DateTime(2027, 1, 4), 900m),
        ],
        Lancamentos = [new(new DateTime(2027, 1, 1), "IPVA", 600m, true)],
        Caixinhas = [new(1, "Reserva", 0m, 300m, null, null)]
    };

    [Fact]
    public void Cada_movimento_cai_no_dia_certo()
    {
        var r = FluxoCaixaCalculadora.Calcular(Entrada(), 60);

        DiaFluxo Dia(int ano, int mes, int dia) => r.Dias.Single(d => d.Data == new DateTime(ano, mes, dia));

        // Hoje: fatura vencida e o aporte de dezembro.
        Assert.Contains(Dia(2026, 12, 11).Movimentos, m => m.Tipo == "Fatura" && m.Valor == -50m);
        Assert.Contains(Dia(2026, 12, 11).Movimentos, m => m.Tipo == "Caixinha" && m.Valor == -300m);
        // Aluguel do dia 10 e salário do dia 5 de dezembro já passaram.
        Assert.DoesNotContain(r.Dias.Where(d => d.Data.Month == 12).SelectMany(d => d.Movimentos), m => m.Descricao is "Aluguel" or "Salário");
        Assert.Contains(Dia(2026, 12, 31).Movimentos, m => m.Descricao == "Internet");
        Assert.Contains(Dia(2027, 1, 1).Movimentos, m => m.Descricao == "IPVA");
        Assert.Contains(Dia(2027, 1, 4).Movimentos, m => m.Tipo == "Fatura" && m.Valor == -900m);
        Assert.Contains(Dia(2027, 1, 5).Movimentos, m => m.Descricao == "Salário" && m.Valor == 4000m);
        Assert.Contains(Dia(2027, 1, 10).Movimentos, m => m.Descricao == "Aluguel");
    }

    [Fact]
    public void Saldo_no_fim_do_mes_bate_com_o_planejamento()
    {
        var entrada = Entrada();
        var fluxo = FluxoCaixaCalculadora.Calcular(entrada, 52); // até 31/01
        var plano = PlanejamentoCalculadora.Calcular(entrada);

        var fimDez = fluxo.Dias.Single(d => d.Data == new DateTime(2026, 12, 31)).Saldo;
        var fimJan = fluxo.Dias.Single(d => d.Data == new DateTime(2027, 1, 31)).Saldo;

        // O teto do mês atual é arredondado no Planejamento; aqui sai por dia.
        Assert.Equal(plano.Meses[0].SaldoFinal, fimDez, 1);
        Assert.Equal(plano.Meses[1].SaldoFinal, fimJan, 1);
    }

    [Fact]
    public void Aponta_o_primeiro_dia_negativo()
    {
        var entrada = new EntradaPlanejamento
        {
            Hoje = Hoje,
            SaldoInicial = 500m,
            Recorrentes = [new("Aluguel", 800m, true, 20)]
        };

        var r = FluxoCaixaCalculadora.Calcular(entrada, 30);

        Assert.Equal(new DateTime(2026, 12, 20), r.PrimeiroNegativo?.Data);
        Assert.Equal(-300m, r.MenorSaldo?.Saldo);
    }
}
