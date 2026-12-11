using FinTrack.Data;
using FinTrack.Models;

namespace FinTrack.Tests;

/// <summary>
/// Números conferidos à mão contra o app do banco no dia da amostra
/// (11/12/2026): fatura aberta R$ 1.611,27 no app, dos quais R$ 119,99 ainda
/// não tinham chegado na Pluggy — sobra R$ 1.491,28. Os meses seguintes são
/// as parcelas já compradas.
/// </summary>
public class FaturaCalculadoraTests
{
    [Theory]
    [InlineData(2027, 1, 4, "1491.28")]
    [InlineData(2027, 2, 4, "504.21")]
    [InlineData(2027, 3, 4, "361.87")]
    [InlineData(2027, 4, 4, "245.09")]
    public void Fatura_aberta_e_futuras_batem_com_o_banco(int ano, int mes, int dia, string esperado)
    {
        var amostra = Amostra.Carregar();
        var faturas = Amostra.Calcular(amostra, Amostra.Importar(amostra));

        var fatura = Assert.Single(faturas, f => f.DataVencimento.Date == new DateTime(ano, mes, dia));
        Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), Math.Round(fatura.ValorCompras, 2));
    }

    [Fact]
    public void Transacao_sem_BillId_cai_na_fatura_certa_pela_data()
    {
        var amostra = Amostra.Carregar();
        var transacoes = Amostra.Importar(amostra);
        var vencimentoPorBill = amostra.Faturas.ToDictionary(f => f.Id, f => f.DueDate.Date);

        // Metade das compras com fatura oficial perde o BillId; a outra metade
        // continua com ele e é de onde a convenção do dia do fechamento é
        // aprendida.
        var semBill = transacoes
            .Where(t => t.PluggyTipo == "DEBIT" && t.PluggyBillId is not null)
            .Where((_, i) => i % 2 == 0)
            .ToList();
        var esperado = semBill.ToDictionary(t => t, t => vencimentoPorBill[t.PluggyBillId!]);
        foreach (var t in semBill) t.PluggyBillId = null;

        var faturas = Amostra.Calcular(amostra, transacoes);

        Assert.NotEmpty(semBill);
        foreach (var t in semBill)
        {
            var onde = faturas.Single(f => f.Transacoes.Contains(t));
            Assert.Equal(esperado[t], onde.DataVencimento.Date);
        }
    }

    [Fact]
    public void Fatura_antiga_alem_do_limite_usado_nao_aparece_como_atrasada()
    {
        var amostra = Amostra.Carregar();
        var vencimentoAntigo = new DateTime(2025, 12, 1);

        // Sem o limite usado, a fatura de dez/2025 parece devendo ~R$ 7 mil.
        var semLimite = Amostra.Calcular(amostra, Amostra.Importar(amostra));
        Assert.True(semLimite.Single(f => f.DataVencimento.Date == vencimentoAntigo).EmAtraso);

        // O cartão inteiro deve R$ 2.722,44 (quase tudo é fatura aberta e
        // parcela futura), então essa dívida não está sendo cobrada.
        var comLimite = Amostra.Calcular(amostra, Amostra.Importar(amostra), Amostra.LimiteUsado);
        var antiga = comLimite.Single(f => f.DataVencimento.Date == vencimentoAntigo);

        Assert.True(antiga.QuitadaForaDaFatura);
        Assert.False(antiga.EmAtraso);
        Assert.Equal(0m, antiga.SaldoRestante);
        Assert.Equal("Quitada fora da fatura", antiga.StatusPagamento);
        Assert.DoesNotContain(comLimite, f => f.EmAtraso);
    }

    [Fact]
    public void Fatura_que_cabe_no_limite_usado_continua_em_aberto()
    {
        var amostra = Amostra.Carregar();

        // Limite usado grande o bastante pra tudo: nada é quitado por fora.
        var faturas = Amostra.Calcular(amostra, Amostra.Importar(amostra), limiteUsado: 1_000_000m);

        Assert.DoesNotContain(faturas, f => f.QuitadaForaDaFatura);
        Assert.Contains(faturas, f => f.EmAtraso);
    }

    [Fact]
    public void Estorno_no_cartao_abate_a_fatura()
    {
        var amostra = Amostra.Carregar();
        var transacoes = Amostra.Importar(amostra);

        var estornos = transacoes.Where(t => t.Desc == "Estorno de compra").ToList();

        Assert.NotEmpty(estornos);
        Assert.All(estornos, t => Assert.Equal(Categorias.Estorno, t.IdCategoria));
        Assert.All(estornos, t => Assert.False(t.IdCategoriaNavigation.Tipo));
    }

    [Fact]
    public void Parcela_futura_fica_fora_do_mes_corrente()
    {
        var amostra = Amostra.Carregar();
        var transacoes = Amostra.Importar(amostra);

        var futuras = transacoes.Where(t => RegrasPluggy.EhLancamentoFuturo(t.Data, Amostra.Hoje)).ToList();

        Assert.NotEmpty(futuras);
        Assert.All(futuras, t => Assert.Equal("PENDING", t.PluggyStatus));
    }
}
