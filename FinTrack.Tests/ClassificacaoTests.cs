using FinTrack.Data;
using FinTrack.Models;

namespace FinTrack.Tests;

/// <summary>
/// Casos tirados do extrato real da amostra (valores e horários originais;
/// nomes, documentos e contas trocados por fictícios).
/// </summary>
public class ClassificacaoTests
{
    private const string CpfTitular = "111.222.333-44";
    private const string CpfOutraPessoa = "555.666.777-88";

    private static PluggyAccountDto Conta(string id) => new() { Id = id, Type = "BANK", Name = "Conta " + id, TaxNumber = CpfTitular };

    private static PluggyTransactionDto Movimento(string id, string tipo, decimal valor, string dataUtc,
        string? categoriaPluggy = null, string? documentoContraparte = null, string descricao = "Transferência")
    {
        var parte = documentoContraparte is null ? null
            : new PluggyPaymentPartyDto { DocumentNumber = new PluggyDocumentDto { Type = "CPF", Value = documentoContraparte } };
        return new PluggyTransactionDto
        {
            Id = id,
            Type = tipo,
            Amount = tipo == "CREDIT" ? valor : -valor,
            Date = DateTime.Parse(dataUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal),
            Description = descricao,
            CategoryId = categoriaPluggy,
            Status = "POSTED",
            PaymentData = parte is null ? null
                : tipo == "CREDIT" ? new PluggyPaymentDataDto { Payer = parte } : new PluggyPaymentDataDto { Receiver = parte }
        };
    }

    private static List<Transacao> Importar(params (PluggyTransactionDto T, PluggyAccountDto Conta)[] itens)
    {
        var lista = itens.Select(i =>
        {
            var transacao = new Transacao { IdUser = 1, IdCategoria = Categorias.OutrasDespesas };
            ImportadorPluggy.Preencher(transacao, i.T, i.Conta, Amostra.Fuso);
            return transacao;
        }).ToList();

        ImportadorPluggy.Classificar(lista, Categorias.Classificador());
        return lista;
    }

    [Fact]
    public void Pix_pago_com_o_cartao_nao_vira_receita_nem_despesa_na_conta()
    {
        // O banco credita o valor na conta e, segundos depois, debita o Pix.
        // O gasto de verdade é a compra que aparece no cartão.
        var conta = Conta("corrente");
        var lista = Importar(
            (Movimento("entrada", "CREDIT", 60m, "2026-12-09T19:47:05Z", RegrasPluggy.CategoriaPluggyTransferenciaInterna), conta),
            (Movimento("saida", "DEBIT", 60m, "2026-12-09T19:47:20Z", documentoContraparte: CpfOutraPessoa), conta));

        Assert.Equal(Categorias.TransferenciaPropriaEntrada, lista[0].IdCategoria);
        Assert.Equal(Categorias.TransferenciaPropriaSaida, lista[1].IdCategoria);
    }

    [Fact]
    public void Entrada_com_o_proprio_cpf_sem_a_outra_ponta_e_receita()
    {
        // 13º chegando por portabilidade de salário: vem no nome do próprio
        // titular, mas nenhuma conta conectada mandou esse dinheiro.
        var lista = Importar(
            (Movimento("ted", "CREDIT", 1485.86m, "2026-12-10T13:00:00Z", documentoContraparte: CpfTitular, descricao: "TED recebida"), Conta("corrente")));

        Assert.True(lista[0].PluggyMesmaTitularidade);
        Assert.Equal(Categorias.OutrasReceitas, lista[0].IdCategoria);
    }

    [Fact]
    public void Entrada_com_o_proprio_cpf_e_saida_igual_em_outra_conta_e_interna()
    {
        var lista = Importar(
            (Movimento("ted", "CREDIT", 1485.86m, "2026-12-10T13:00:00Z", documentoContraparte: CpfTitular), Conta("corrente")),
            (Movimento("envio", "DEBIT", 1485.86m, "2026-12-10T12:58:00Z", documentoContraparte: CpfTitular), Conta("outro-banco")));

        Assert.Equal(Categorias.TransferenciaPropriaEntrada, lista[0].IdCategoria);
        Assert.Equal(Categorias.TransferenciaPropriaSaida, lista[1].IdCategoria);
    }

    [Fact]
    public void Estorno_nao_herda_a_categoria_de_despesa_do_comercio()
    {
        var cartao = new PluggyAccountDto { Id = "cartao", Type = "CREDIT", Name = "Cartão" };
        var estorno = new PluggyTransactionDto
        {
            Id = "estorno",
            Type = "CREDIT",
            Amount = -10.76m,
            Date = new DateTime(2026, 11, 28, 15, 0, 0, DateTimeKind.Utc),
            Description = "Estorno de Uber",
            Merchant = new PluggyMerchantDto { Name = "Uber" },
            Status = "PENDING"
        };
        var transacao = new Transacao { IdUser = 1, IdCategoria = Categorias.OutrasDespesas };
        ImportadorPluggy.Preencher(transacao, estorno, cartao, Amostra.Fuso);

        // O usuário já pôs as corridas do Uber em Transporte.
        var porComercio = new Dictionary<string, int> { [ComercioHelper.ChaveComercio("Uber", "Estorno de Uber")] = Categorias.Transporte };
        ImportadorPluggy.Classificar([transacao], Categorias.Classificador(porComercio));

        Assert.Equal(Categorias.Estorno, transacao.IdCategoria);
    }

    [Fact]
    public void Reprocessamento_corrige_linha_antiga_mas_respeita_edicao_manual()
    {
        var cartao = new PluggyAccountDto { Id = "cartao", Type = "CREDIT", Name = "Cartão" };
        PluggyTransactionDto Estorno(string id) => new()
        {
            Id = id, Type = "CREDIT", Amount = -15.07m, Description = "Estorno de compra", Status = "POSTED",
            Date = new DateTime(2026, 11, 28, 15, 0, 0, DateTimeKind.Utc)
        };

        // Gravada pela versão antiga: genérica e com a data em UTC.
        var antiga = new Transacao { Id = 1, IdUser = 1, PluggyTransactionId = "a", IdCategoria = Categorias.OutrasReceitas, Desc = "x", Data = new DateTime(2026, 11, 28, 15, 0, 0) };
        // Editada à mão pelo usuário.
        var editada = new Transacao { Id = 2, IdUser = 1, PluggyTransactionId = "b", IdCategoria = Categorias.OutrasReceitas, Desc = "Meu ajuste", Valor = 1m, EditadaManualmente = true };

        ImportadorPluggy.Preencher(antiga, Estorno("a"), cartao, Amostra.Fuso);
        ImportadorPluggy.Preencher(editada, Estorno("b"), cartao, Amostra.Fuso);
        var alteradas = ImportadorPluggy.Classificar([antiga, editada], Categorias.Classificador());

        Assert.Equal(1, alteradas);
        Assert.Equal(Categorias.Estorno, antiga.IdCategoria);
        Assert.Equal(new DateTime(2026, 11, 28, 12, 0, 0), antiga.Data);

        Assert.Equal(Categorias.OutrasReceitas, editada.IdCategoria);
        Assert.Equal("Meu ajuste", editada.Desc);
        Assert.Equal(1m, editada.Valor);
        Assert.Equal("POSTED", editada.PluggyStatus);
    }

    [Fact]
    public void Data_da_Pluggy_em_UTC_vira_o_dia_local()
    {
        // 01:43 UTC do dia 28 ainda é dia 27 em Fortaleza.
        var local = RegrasPluggy.ParaHorarioLocal(new DateTime(2026, 9, 28, 1, 43, 0, DateTimeKind.Utc), Amostra.Fuso);
        Assert.Equal(new DateTime(2026, 9, 27, 22, 43, 0), local);
    }
}
