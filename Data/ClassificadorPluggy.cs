namespace FinTrack.Data;

/// <summary>
/// Ids das categorias de sistema que a importação usa. As antigas têm Id
/// fixo (seed); as novas são achadas pela <see cref="Models.Categoria.Chave"/>
/// no começo de cada sincronização, porque o Id delas depende de quantas
/// categorias o usuário já tinha criado quando a migration rodou.
/// </summary>
public sealed record CategoriasSistema(
    int OutrasReceitas,
    int OutrasDespesas,
    int InvestimentoAplicacao,
    int InvestimentoResgate,
    int PagamentoFatura,
    int RecebimentoFatura,
    int Estorno,
    int TransferenciaPropriaSaida,
    int TransferenciaPropriaEntrada)
{
    public const string ChaveEstorno = "estorno";
    public const string ChaveTransferenciaPropriaSaida = "transferencia-propria-saida";
    public const string ChaveTransferenciaPropriaEntrada = "transferencia-propria-entrada";

    /// <summary>
    /// Categorias que a própria importação decide por regra (não por gosto do
    /// usuário). Uma linha não editada à mão que esteja numa delas é sempre
    /// recalculada — se a regra deixou de valer, ela sai.
    /// </summary>
    public bool EhDeRegra(int idCategoria) =>
        idCategoria == PagamentoFatura || idCategoria == RecebimentoFatura
        || idCategoria == Estorno
        || idCategoria == TransferenciaPropriaSaida || idCategoria == TransferenciaPropriaEntrada
        || idCategoria == InvestimentoAplicacao || idCategoria == InvestimentoResgate;

    public bool EhGenerica(int idCategoria) => idCategoria == OutrasReceitas || idCategoria == OutrasDespesas;
}

/// <summary>O que a regra de categoria precisa saber de uma transação.</summary>
public sealed record DadosClassificacao(
    string? ContaTipo,
    bool EhCredito,
    string? Descricao,
    string? CategoriaPluggyId,
    string? MerchantNome,
    bool PixNoCredito,
    bool TransferenciaEntreContasProprias);

/// <summary>
/// Decide a categoria de uma transação importada. Antes morava inteira dentro
/// de Pages/App/Configuracoes/Pluggy.cshtml; saiu de lá pra poder ser testada
/// e reaplicada nas transações já gravadas.
/// </summary>
public class ClassificadorPluggy(
    CategoriasSistema categorias,
    IReadOnlyDictionary<string, int> categoriaPorComercio,
    IReadOnlyDictionary<int, bool> categoriaEhDespesa)
{
    /// <summary>
    /// Palavras-chave conhecidas na descrição -> categoria real do FinTrack.
    /// Só se aplica a débitos. Primeira que bater vence.
    /// </summary>
    private static readonly (string Chave, int IdCategoria)[] PalavrasChaveCategoria =
    [
        ("ifood", 5), ("sra cantina", 5), ("grupo madero", 5), ("farofa", 5), ("sorveteria", 5), ("emporio do pao", 5),
        ("uber", 7),
        ("amazon", 11), ("oboticario", 11),
        ("totalpass", 8), ("drogaria", 8),
        ("barbearia", 10), ("ingresso.com", 10),
        ("claude", 12), ("anthropic", 12), ("apple.com", 12), ("discord", 12), ("nucel", 12), ("livepix", 12), ("steam", 12)
    ];

    /// <summary>
    /// Descrições conhecidas de movimentação interna (aplicação/resgate
    /// automático, pagamento da própria fatura): par (categoria se débito,
    /// categoria se crédito). O sinal decide qual lado do par, então a
    /// categoria sempre combina com o sinal.
    /// </summary>
    private Dictionary<string, (int Despesa, int Receita)> MapaMovimentacaoInterna => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Aplicação RDB"] = (categorias.InvestimentoAplicacao, categorias.InvestimentoResgate),
        ["Resgate RDB"] = (categorias.InvestimentoAplicacao, categorias.InvestimentoResgate),
        ["Aplicação em Tesouro Direto"] = (categorias.InvestimentoAplicacao, categorias.InvestimentoResgate),
        ["Valor recebido de Investimentos"] = (categorias.InvestimentoAplicacao, categorias.InvestimentoResgate),
        ["Valor transferido para Investimentos"] = (categorias.InvestimentoAplicacao, categorias.InvestimentoResgate),
        ["Pagamento de fatura"] = (categorias.PagamentoFatura, categorias.RecebimentoFatura),
        ["Pagamento recebido"] = (categorias.PagamentoFatura, categorias.RecebimentoFatura)
    };

    /// <summary>
    /// Dinheiro entrando num cartão é pagamento de fatura ou estorno. O
    /// categoryId da Pluggy separa os dois sem depender da descrição; a
    /// descrição fica de segunda opção pra conector que não categorize.
    /// </summary>
    public bool EhPagamentoDeFatura(string? contaTipo, bool ehCredito, string? descricao, string? categoriaPluggyId)
    {
        if (contaTipo != "CREDIT" || !ehCredito) return false;

        return categoriaPluggyId == RegrasPluggy.CategoriaPluggyPagamentoCartao
               || (descricao is { Length: > 0 } d
                   && MapaMovimentacaoInterna.TryGetValue(d, out var par)
                   && par.Receita == categorias.RecebimentoFatura);
    }

    public int Classificar(DadosClassificacao d)
    {
        var descricao = d.Descricao ?? "";

        if (EhPagamentoDeFatura(d.ContaTipo, d.EhCredito, descricao, d.CategoriaPluggyId))
            return categorias.RecebimentoFatura;

        if (d.PixNoCredito || d.TransferenciaEntreContasProprias)
            return d.EhCredito ? categorias.TransferenciaPropriaEntrada : categorias.TransferenciaPropriaSaida;

        if (descricao.Length > 0 && MapaMovimentacaoInterna.TryGetValue(descricao, out var par))
            return d.EhCredito ? par.Receita : par.Despesa;

        // Herda a categoria que o usuário deu pro mesmo comércio — mas só se
        // ela combinar com o sinal. "Estorno de Uber" tem o mesmo comércio do
        // Uber, e herdar "Transporte" faria o estorno somar como gasto.
        if (categoriaPorComercio.TryGetValue(ComercioHelper.ChaveComercio(d.MerchantNome, descricao), out var idPorComercio)
            && categoriaEhDespesa.TryGetValue(idPorComercio, out var ehDespesa)
            && RegrasPluggy.CategoriaCombinaComSinal(ehDespesa, d.EhCredito))
            return idPorComercio;

        if (!d.EhCredito && CategoriaPorPalavraChave(descricao) is int idPorPalavraChave)
            return idPorPalavraChave;

        // Crédito no cartão que não é pagamento de fatura = estorno/reembolso
        // de compra: abate a fatura, e não é renda.
        if (d.EhCredito && d.ContaTipo == "CREDIT")
            return categorias.Estorno;

        return d.EhCredito ? categorias.OutrasReceitas : categorias.OutrasDespesas;
    }

    /// <summary>
    /// Reprocessamento de uma linha já gravada (e não editada à mão). Não
    /// re-deriva tudo do zero: a linha pode ter sido recategorizada pelo
    /// usuário antes de existir a marca de "editada à mão". Só troca a
    /// categoria quando:
    /// <list type="bullet">
    /// <item>a atual contradiz o sinal da transação;</item>
    /// <item>a atual ou a nova é uma categoria decidida por regra (pagamento
    /// de fatura, estorno, transferência própria, investimento) e as duas
    /// diferem — a regra mudou de ideia, então vale a regra;</item>
    /// <item>a atual é a genérica ("Outras ...") e a regra achou uma melhor.</item>
    /// </list>
    /// </summary>
    public int Reclassificar(int idCategoriaAtual, DadosClassificacao d)
    {
        var nova = Classificar(d);
        if (nova == idCategoriaAtual) return idCategoriaAtual;

        if (categoriaEhDespesa.TryGetValue(idCategoriaAtual, out var atualEhDespesa)
            && !RegrasPluggy.CategoriaCombinaComSinal(atualEhDespesa, d.EhCredito))
            return nova;

        if (categorias.EhDeRegra(idCategoriaAtual) || categorias.EhDeRegra(nova)) return nova;

        if (categorias.EhGenerica(idCategoriaAtual)) return nova;

        return idCategoriaAtual;
    }

    private static int? CategoriaPorPalavraChave(string descricao)
    {
        foreach (var (chave, idCategoria) in PalavrasChaveCategoria)
        {
            if (descricao.Contains(chave, StringComparison.OrdinalIgnoreCase)) return idCategoria;
        }

        return null;
    }
}
