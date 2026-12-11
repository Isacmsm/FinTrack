using System;
using System.Collections.Generic;

namespace FinTrack.Models;

public partial class Transacao
{
    public int Id { get; set; }

    public int IdUser { get; set; }

    public string? Desc { get; set; }

    public int IdCategoria { get; set; }

    public decimal Valor { get; set; }

    public DateTime Data { get; set; }

    public string? PluggyTransactionId { get; set; }

    /// <summary>
    /// Categoria e categoryId originais da Pluggy, só pra observação — ainda
    /// não usados em nenhuma regra. Guardados pra dar pra ver, com dados
    /// reais, se a taxonomia da Pluggy tem valores tipo "Investments" que
    /// dariam uma regra de detecção melhor que casar texto de descrição.
    /// </summary>
    public string? PluggyCategoria { get; set; }

    public string? PluggyCategoriaId { get; set; }

    /// <summary>
    /// Comércio extraído pela Pluggy (transaction.merchant) — separado da
    /// descrição bruta, então não sofre com variação de sufixo tipo "IFOOD
    /// *IFOOD 4471" vs "IFOOD *IFOOD 9902". Nem toda transação tem merchant
    /// (o exemplo da própria documentação da Pluggy já vem com null).
    /// </summary>
    public string? MerchantNome { get; set; }

    public string? MerchantCnpj { get; set; }

    /// <summary>
    /// Conta/cartão de origem na Pluggy (account.id/name/type) — antes só o
    /// nome da conta era usado, como fallback de descrição, e se perdia.
    /// Guardado pra viabilizar a seção Cartões (agrupar por conta).
    /// </summary>
    public string? ContaPluggyId { get; set; }

    public string? ContaNome { get; set; }

    public string? ContaTipo { get; set; }

    /// <summary>
    /// creditCardMetadata da Pluggy — billId/billForecastDate só vêm em
    /// conectores Open Finance segundo a documentação; pra Meu Pluggy podem
    /// ficar nulos, e aí Faturas cai pro fallback de agrupar por
    /// (conta, mês/ano de Data). Parcelamento (installmentNumber/Total)
    /// já foi confirmado com o próprio Item Meu Pluggy do usuário.
    /// </summary>
    public string? PluggyBillId { get; set; }

    /// <summary>Formato YYYY-MM devolvido pela Pluggy, não uma data completa.</summary>
    public string? PluggyFaturaPrevista { get; set; }

    public int? PluggyParcelaAtual { get; set; }

    public int? PluggyParcelaTotal { get; set; }

    public decimal? PluggyValorCompraTotal { get; set; }

    public DateTime? PluggyDataCompra { get; set; }

    /// <summary>
    /// Só preenchido quando a Pluggy manda amountInAccountCurrency — ou
    /// seja, quando a transação foi feita em moeda diferente da conta
    /// (compra internacional). Valor é sempre o convertido em BRL; aqui
    /// fica o valor e o código da moeda original, só pra exibição.
    /// </summary>
    public string? MoedaOriginalCodigo { get; set; }

    public decimal? ValorMoedaOriginal { get; set; }

    /// <summary>
    /// "DEBIT" ou "CREDIT", como a Pluggy mandou. <see cref="Valor"/> é sempre
    /// positivo e o sinal fica implícito na categoria (receita/despesa) — este
    /// campo guarda o sinal real da origem, pra regra que impede um crédito de
    /// cair numa categoria de despesa (e o contrário) poder ser reaplicada a
    /// cada sincronização.
    /// </summary>
    public string? PluggyTipo { get; set; }

    /// <summary>"POSTED" ou "PENDING". Pendente pode mudar de valor/data ou sumir na Pluggy.</summary>
    public string? PluggyStatus { get; set; }

    /// <summary>
    /// creditCardMetadata.billPostDate: dia em que o lançamento entrou no
    /// cartão (já no calendário do banco, sem hora). É ele que decide a
    /// fatura — a data da compra pode ser dias antes.
    /// </summary>
    public DateTime? PluggyDataLancamento { get; set; }

    /// <summary>
    /// true quando a contraparte (quem pagou, num crédito; quem recebeu, num
    /// débito) tem o mesmo CPF/CNPJ do dono da conta. O documento em si não é
    /// gravado — só o resultado da comparação.
    /// </summary>
    public bool? PluggyMesmaTitularidade { get; set; }

    /// <summary>
    /// O usuário mexeu nesta linha (categoria, valor, data ou descrição).
    /// A sincronização reprocessa toda transação importada a cada vez —
    /// menos estas, que ficam exatamente como o usuário deixou.
    /// </summary>
    public bool EditadaManualmente { get; set; }

    public virtual Categoria IdCategoriaNavigation { get; set; } = null!;

    public virtual Usuario IdUserNavigation { get; set; } = null!;
}
