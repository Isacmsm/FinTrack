namespace FinTrack.Data;

/// <summary>
/// Regras gerais que transformam o que a Pluggy manda em transações do
/// FinTrack. Nada aqui depende de banco de dados, de usuário ou de banco
/// emissor: são funções puras, testadas em FinTrack.Tests com amostras reais
/// (anonimizadas), e aplicadas de novo a cada sincronização — inclusive nas
/// transações que já estavam gravadas, menos as que o usuário editou à mão.
/// </summary>
public static class RegrasPluggy
{
    /// <summary>Taxonomia da Pluggy (igual pra qualquer banco): "Transfer - Internal".</summary>
    public const string CategoriaPluggyTransferenciaInterna = "05060000";

    /// <summary>"Credit card payment" na taxonomia da Pluggy.</summary>
    public const string CategoriaPluggyPagamentoCartao = "05100000";

    /// <summary>Janela pra considerar duas linhas da mesma conta como um único movimento (entrada e saída casadas).</summary>
    public static readonly TimeSpan JanelaMovimentoCasado = TimeSpan.FromMinutes(2);

    /// <summary>Tolerância em dias pra casar uma transferência entre duas contas do mesmo dono (TED/DOC compensam no dia seguinte).</summary>
    public const int DiasTransferenciaEntreContas = 3;

    // ----------------------------------------------------------------------
    // Datas
    // ----------------------------------------------------------------------

    /// <summary>
    /// A Pluggy manda <c>date</c> em UTC (ex.: "2026-09-28T01:43:52Z", que em
    /// Brasília ainda é dia 27 às 22:43). Gravar cru jogava a compra no dia —
    /// às vezes no mês, e na fatura — errado. Aqui vira o horário de quem usa o
    /// app; o fuso é parâmetro pra regra não depender da máquina.
    /// </summary>
    public static DateTime ParaHorarioLocal(DateTime instante, TimeZoneInfo fuso)
    {
        var utc = instante.Kind switch
        {
            DateTimeKind.Utc => instante,
            DateTimeKind.Local => instante.ToUniversalTime(),
            _ => DateTime.SpecifyKind(instante, DateTimeKind.Utc)
        };

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, fuso), DateTimeKind.Unspecified);
    }

    /// <summary>
    /// Parcela futura e compra com data depois de hoje são previsão, não gasto:
    /// ficam fora do gasto do mês e de "Últimas transações". Continuam valendo
    /// pra fatura e pro planejamento.
    /// </summary>
    public static bool EhLancamentoFuturo(DateTime data, DateTime hoje) => data.Date > hoje.Date;

    // ----------------------------------------------------------------------
    // Sinal x categoria
    // ----------------------------------------------------------------------

    /// <summary>
    /// <see cref="Models.Categoria.Tipo"/> true = despesa. Um crédito (dinheiro
    /// entrando: estorno, reembolso, salário) nunca pode ficar numa categoria
    /// de despesa, e um débito nunca numa de receita — senão um estorno do
    /// Uber herda "Transporte" e SOMA na fatura em vez de abater.
    /// </summary>
    public static bool CategoriaCombinaComSinal(bool categoriaEhDespesa, bool ehCredito) => categoriaEhDespesa != ehCredito;

    // ----------------------------------------------------------------------
    // Movimentações internas
    // ----------------------------------------------------------------------

    public sealed record MovimentoConta(
        string Id,
        string ContaId,
        bool EhCredito,
        decimal Valor,
        DateTime Instante,
        string? CategoriaPluggyId);

    /// <summary>
    /// Pix pago com o cartão de crédito: o banco põe o dinheiro na conta
    /// ("Transfer - Internal") e no mesmo instante tira pro Pix. As duas linhas
    /// da conta são movimentação interna — o gasto de verdade é a compra que
    /// aparece no cartão (com a tarifa). Sem isso, o mesmo Pix contava como
    /// receita, como despesa na conta e de novo como despesa no cartão.
    ///
    /// <para>
    /// Regra: um crédito "Transfer - Internal" e um débito do mesmo valor, na
    /// mesma conta, com no máximo <see cref="JanelaMovimentoCasado"/> de
    /// diferença. Cada linha casa com uma só. Devolve os ids das duas pontas.
    /// </para>
    /// </summary>
    public static HashSet<string> ParesEntradaSaidaImediata(IEnumerable<MovimentoConta> movimentos)
    {
        var lista = movimentos.ToList();
        var usados = new HashSet<string>();

        var entradas = lista
            .Where(m => m.EhCredito && m.CategoriaPluggyId == CategoriaPluggyTransferenciaInterna)
            .OrderBy(m => m.Instante);

        foreach (var entrada in entradas)
        {
            var saida = lista
                .Where(m => !m.EhCredito
                            && m.ContaId == entrada.ContaId
                            && !usados.Contains(m.Id)
                            && Math.Abs(m.Valor - entrada.Valor) < 0.005m
                            && (m.Instante - entrada.Instante).Duration() <= JanelaMovimentoCasado)
                .OrderBy(m => (m.Instante - entrada.Instante).Duration())
                .FirstOrDefault();

            if (saida is null) continue;

            usados.Add(entrada.Id);
            usados.Add(saida.Id);
        }

        return usados;
    }

    public sealed record MovimentoTitularidade(
        string Id,
        string ContaId,
        bool EhCredito,
        decimal Valor,
        DateTime Data,
        bool MesmaTitularidade);

    /// <summary>
    /// Transferência entre contas do próprio dono só é movimentação interna
    /// quando as DUAS pontas estão no FinTrack: a entrada (ou saída) com o CPF
    /// do próprio usuário precisa de uma saída (ou entrada) do mesmo valor, em
    /// outra conta conectada, em até <see cref="DiasTransferenciaEntreContas"/>
    /// dias. Sem a outra ponta é dinheiro de fora de verdade — salário ou 13º
    /// que chega por portabilidade vêm no nome do próprio dono e são receita.
    /// </summary>
    public static HashSet<string> TransferenciasEntreContasProprias(IEnumerable<MovimentoTitularidade> movimentos)
    {
        var lista = movimentos.ToList();
        var usados = new HashSet<string>();

        foreach (var origem in lista.Where(m => m.MesmaTitularidade).OrderBy(m => m.Data))
        {
            if (usados.Contains(origem.Id)) continue;

            var par = lista
                .Where(m => m.ContaId != origem.ContaId
                            && m.EhCredito != origem.EhCredito
                            && !usados.Contains(m.Id)
                            && Math.Abs(m.Valor - origem.Valor) < 0.005m
                            && Math.Abs((m.Data.Date - origem.Data.Date).TotalDays) <= DiasTransferenciaEntreContas)
                .OrderBy(m => Math.Abs((m.Data - origem.Data).TotalMinutes))
                .FirstOrDefault();

            if (par is null) continue;

            usados.Add(origem.Id);
            usados.Add(par.Id);
        }

        return usados;
    }

    /// <summary>
    /// Compara documentos ignorando pontuação ("123.456.789-00" = "12345678900").
    /// Documento vazio nunca é igual a nada.
    /// </summary>
    public static bool MesmoDocumento(string? a, string? b)
    {
        var da = SoDigitos(a);
        var db = SoDigitos(b);
        return da.Length > 0 && da == db;
    }

    private static string SoDigitos(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());
}
