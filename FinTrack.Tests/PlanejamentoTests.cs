using FinTrack.Data;

namespace FinTrack.Tests;

/// <summary>
/// Valores inventados: o que importa é a regra de cada mês, não os números de
/// ninguém.
/// </summary>
public class PlanejamentoTests
{
    private static readonly DateTime Hoje = new(2026, 12, 11);

    [Fact]
    public void Mes_atual_ignora_recorrente_que_ja_passou_e_teto_e_proporcional()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 2,
            SaldoInicial = 1000m,
            TetoGastosMensal = 310m,
            Recorrentes =
            [
                new("Salário", 3000m, false, 5),   // já caiu em dezembro
                new("Aluguel", 800m, true, 15),     // ainda vence em dezembro
            ]
        });

        var dez = r.Meses[0];
        Assert.True(dez.Parcial);
        Assert.Equal(0m, dez.TotalEntradas);
        Assert.Equal(800m, dez.TotalFixas);
        // 21 dias de 31 (do dia 11 ao 31, contando hoje)
        Assert.Equal(210m, dez.Teto);
        Assert.Equal(1000m - 800m - 210m, dez.SaldoFinal);

        var jan = r.Meses[1];
        Assert.False(jan.Parcial);
        Assert.Equal(3000m, jan.TotalEntradas);
        Assert.Equal(310m, jan.Teto);
        Assert.Equal(dez.SaldoFinal + 3000m - 800m - 310m, jan.SaldoFinal);
    }

    [Fact]
    public void Dia_31_cai_no_ultimo_dia_de_fevereiro()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = new DateTime(2027, 2, 27),
            Meses = 1,
            Recorrentes = [new("Internet", 100m, true, 31)]
        });

        Assert.Equal(100m, r.Meses[0].TotalFixas);
    }

    [Fact]
    public void Fatura_entra_no_mes_do_vencimento_e_vencida_entra_no_mes_atual()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 3,
            Faturas =
            [
                new("Cartão A", new DateTime(2026, 11, 20), 150m), // vencida
                new("Cartão A", new DateTime(2027, 1, 4), 900m),
                new("Cartão A", new DateTime(2027, 2, 4), 400m),
            ]
        });

        Assert.Equal(150m, r.Meses[0].TotalFaturas);
        Assert.Equal(900m, r.Meses[1].TotalFaturas);
        Assert.Equal(400m, r.Meses[2].TotalFaturas);
    }

    [Fact]
    public void Lancamento_planejado_so_conta_no_seu_mes()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 3,
            Lancamentos =
            [
                new(new DateTime(2027, 1, 1), "IPVA", 600m, true),
                new(new DateTime(2027, 2, 1), "Venda de algo", 250m, false),
            ]
        });

        Assert.Equal(0m, r.Meses[0].TotalPlanejadas);
        Assert.Equal(600m, r.Meses[1].TotalPlanejadas);
        Assert.Equal(250m, r.Meses[2].TotalEntradas);
    }

    [Fact]
    public void Caixinha_para_de_receber_quando_bate_a_meta()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 4,
            Caixinhas = [new(1, "Reserva", 700m, 200m, 1000m, null)]
        });

        Assert.Equal(new[] { 200m, 100m, 0m, 0m }, r.Meses.Select(m => m.TotalCaixinhas));

        var p = Assert.Single(r.Caixinhas);
        Assert.Equal(1000m, p.SaldoNoFim);
        // Faltam 300 com 200/mês: o aporte de dezembro conta, então chega em janeiro.
        Assert.Equal(new DateTime(2027, 1, 1), p.MesAtingeMeta);
    }

    [Fact]
    public void Caixinha_com_prazo_calcula_aporte_necessario()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 6,
            Caixinhas = [new(1, "Viagem", 0m, 100m, 1200m, new DateTime(2027, 5, 1))]
        });

        var p = Assert.Single(r.Caixinhas);
        // Dezembro a maio, contando os dois: 6 meses.
        Assert.Equal(200m, p.AporteNecessario);
        Assert.Equal(new DateTime(2027, 11, 1), p.MesAtingeMeta);
        Assert.False(p.ChegaNoPrazo);
    }

    [Fact]
    public void Caixinha_sem_aporte_nao_tem_previsao()
    {
        var r = PlanejamentoCalculadora.Calcular(new EntradaPlanejamento
        {
            Hoje = Hoje,
            Meses = 3,
            Caixinhas = [new(1, "Parada", 50m, 0m, 500m, null)]
        });

        var p = Assert.Single(r.Caixinhas);
        Assert.Null(p.MesAtingeMeta);
        Assert.Null(p.AporteNecessario);
        Assert.Equal(0m, r.Meses.Sum(m => m.TotalCaixinhas));
    }

    [Fact]
    public void Fatura_quitada_ou_zerada_nao_entra_no_planejamento()
    {
        var abertas = PlanejamentoCalculadora.FaturasEmAberto(
        [
            new FaturaResumo { ContaNome = "A", DataVencimento = new DateTime(2027, 1, 4), TotalOficial = 300m },
            new FaturaResumo { ContaNome = "A", DataVencimento = new DateTime(2026, 12, 4), TotalOficial = 0m },
            new FaturaResumo { ContaNome = "A", DataVencimento = new DateTime(2026, 11, 4), TotalOficial = 80m, QuitadaForaDaFatura = true },
        ]);

        var f = Assert.Single(abertas);
        Assert.Equal(300m, f.Valor);
    }
}
