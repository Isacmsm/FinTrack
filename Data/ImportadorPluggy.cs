using System.Globalization;
using FinTrack.Models;

namespace FinTrack.Data;

/// <summary>
/// Copia o que a Pluggy manda pra dentro de uma <see cref="Transacao"/>. Roda
/// tanto pra linha nova quanto pra linha que já existia: a importação deixou
/// de "congelar" a primeira versão que chegou — pendente muda de valor, data
/// em UTC precisava virar local, e uma regra corrigida tem que valer pros
/// meses antigos também.
///
/// <para>
/// O que o usuário edita à mão (<see cref="Transacao.EditadaManualmente"/>)
/// nunca é sobrescrito: descrição, valor, data e categoria ficam como ele
/// deixou; só os metadados da Pluggy (status, fatura, parcela...) são
/// atualizados.
/// </para>
/// </summary>
public static class ImportadorPluggy
{
    public static void Preencher(Transacao destino, PluggyTransactionDto t, PluggyAccountDto conta, TimeZoneInfo fuso)
    {
        var ehNova = destino.Id == 0 && destino.PluggyTransactionId is null;

        destino.PluggyTransactionId = t.Id;
        destino.PluggyCategoria = t.Category;
        destino.PluggyCategoriaId = t.CategoryId;
        destino.MerchantNome = t.Merchant?.Name;
        destino.MerchantCnpj = t.Merchant?.Cnpj;
        destino.ContaPluggyId = conta.Id;
        destino.ContaNome = conta.Name;
        destino.ContaTipo = conta.Type;
        destino.PluggyTipo = t.Type;
        destino.PluggyStatus = t.Status;
        destino.PluggyBillId = t.CreditCardMetadata?.BillId;
        destino.PluggyFaturaPrevista = t.CreditCardMetadata?.BillForecastDate;
        destino.PluggyDataLancamento = DataSemHora(t.CreditCardMetadata?.BillPostDate);
        destino.PluggyParcelaAtual = t.CreditCardMetadata?.InstallmentNumber;
        destino.PluggyParcelaTotal = t.CreditCardMetadata?.TotalInstallments;
        destino.PluggyValorCompraTotal = t.CreditCardMetadata?.TotalAmount;
        destino.PluggyDataCompra = t.CreditCardMetadata?.PurchaseDate is DateTime compra
            ? RegrasPluggy.ParaHorarioLocal(compra, fuso)
            : null;
        destino.MoedaOriginalCodigo = t.AmountInAccountCurrency.HasValue ? t.CurrencyCode : null;
        destino.ValorMoedaOriginal = t.AmountInAccountCurrency.HasValue ? Math.Abs(t.Amount) : null;
        destino.PluggyMesmaTitularidade = MesmaTitularidade(t, conta);

        if (!ehNova && destino.EditadaManualmente) return;

        destino.Desc = string.IsNullOrWhiteSpace(t.Description) ? conta.Name : t.Description;

        // Compra internacional: Amount vem na moeda original (ex.: USD),
        // AmountInAccountCurrency é o que realmente saiu da conta em BRL.
        destino.Valor = Math.Abs(t.AmountInAccountCurrency ?? t.Amount);
        destino.Data = RegrasPluggy.ParaHorarioLocal(t.Date, fuso);
    }

    /// <summary>
    /// A contraparte tem o mesmo documento do titular? Crédito olha quem pagou,
    /// débito olha quem recebeu. Null quando a Pluggy não manda um dos dois.
    /// </summary>
    public static bool? MesmaTitularidade(PluggyTransactionDto t, PluggyAccountDto conta)
    {
        if (string.IsNullOrWhiteSpace(conta.TaxNumber)) return null;

        var contraparte = t.Type == "CREDIT" ? t.PaymentData?.Payer : t.PaymentData?.Receiver;
        var documento = contraparte?.DocumentNumber?.Value;
        if (string.IsNullOrWhiteSpace(documento)) return null;

        return RegrasPluggy.MesmoDocumento(documento, conta.TaxNumber);
    }

    public static DateTime? DataSemHora(string? yyyyMMdd) =>
        DateTime.TryParseExact(yyyyMMdd, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;

    public static DadosClassificacao DadosDe(Transacao t, bool pixNoCredito, bool transferenciaPropria) => new(
        t.ContaTipo,
        t.PluggyTipo == "CREDIT",
        t.Desc,
        t.PluggyCategoriaId,
        t.MerchantNome,
        pixNoCredito,
        transferenciaPropria);

    /// <summary>
    /// Aplica as regras que olham várias transações ao mesmo tempo (Pix pago
    /// com o cartão, transferência entre contas do próprio dono) e decide a
    /// categoria de cada uma. Linha nova recebe a categoria da regra; linha
    /// já gravada passa por <see cref="ClassificadorPluggy.Reclassificar"/>;
    /// linha editada à mão não é tocada.
    /// </summary>
    /// <returns>Quantas linhas já gravadas mudaram de categoria.</returns>
    public static int Classificar(IReadOnlyCollection<Transacao> transacoes, ClassificadorPluggy classificador)
    {
        var importadas = transacoes
            .Where(t => t.PluggyTransactionId is not null && t.PluggyTipo is not null)
            .ToList();

        var pixNoCredito = RegrasPluggy.ParesEntradaSaidaImediata(importadas
            .Where(t => t.ContaTipo != "CREDIT")
            .Select(t => new RegrasPluggy.MovimentoConta(
                t.PluggyTransactionId!, t.ContaPluggyId ?? "", t.PluggyTipo == "CREDIT", t.Valor, t.Data, t.PluggyCategoriaId)));

        var transferenciasProprias = RegrasPluggy.TransferenciasEntreContasProprias(importadas
            .Where(t => t.ContaTipo != "CREDIT" && !pixNoCredito.Contains(t.PluggyTransactionId!))
            .Select(t => new RegrasPluggy.MovimentoTitularidade(
                t.PluggyTransactionId!, t.ContaPluggyId ?? "", t.PluggyTipo == "CREDIT", t.Valor, t.Data,
                t.PluggyMesmaTitularidade == true)));

        var alteradas = 0;
        foreach (var t in importadas)
        {
            if (t.EditadaManualmente) continue;

            var dados = DadosDe(t,
                pixNoCredito.Contains(t.PluggyTransactionId!),
                transferenciasProprias.Contains(t.PluggyTransactionId!));

            if (t.Id == 0)
            {
                t.IdCategoria = classificador.Classificar(dados);
                continue;
            }

            var nova = classificador.Reclassificar(t.IdCategoria, dados);
            if (nova == t.IdCategoria) continue;

            t.IdCategoria = nova;
            alteradas++;
        }

        return alteradas;
    }
}
