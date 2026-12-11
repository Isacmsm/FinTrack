using System.Text.Json;
using FinTrack.Data;
using FinTrack.Models;

namespace FinTrack.Tests;

/// <summary>
/// Carrega a amostra anonimizada (Fixtures/cartao-anonimizado.json) e passa
/// pelo mesmo caminho da importação real: ImportadorPluggy.Preencher →
/// ImportadorPluggy.Classificar → FaturaCalculadora.Calcular.
/// </summary>
internal static class Amostra
{
    /// <summary>Fuso fixo de Fortaleza (UTC−3, sem horário de verão) — o teste não depende do fuso da máquina.</summary>
    public static readonly TimeZoneInfo Fuso =
        TimeZoneInfo.CreateCustomTimeZone("UTC-3", TimeSpan.FromHours(-3), "UTC-3", "UTC-3");

    /// <summary>Dia em que a amostra foi tirada.</summary>
    public static readonly DateTime Hoje = new(2026, 12, 11);

    public const decimal LimiteUsado = 2722.44m;

    public sealed class Arquivo
    {
        public PluggyAccountDto Conta { get; set; } = new();
        public List<PluggyBillDto> Faturas { get; set; } = [];
        public List<PluggyTransactionDto> Transacoes { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static Arquivo Carregar()
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, "Fixtures", "cartao-anonimizado.json");
        return JsonSerializer.Deserialize<Arquivo>(File.ReadAllText(caminho), Opcoes)!;
    }

    public static List<Transacao> Importar(Arquivo a)
    {
        var lista = new List<Transacao>();
        foreach (var t in a.Transacoes)
        {
            var transacao = new Transacao { IdUser = 1, IdCategoria = Categorias.OutrasDespesas };
            ImportadorPluggy.Preencher(transacao, t, a.Conta, Fuso);
            lista.Add(transacao);
        }

        ImportadorPluggy.Classificar(lista, Categorias.Classificador());
        Categorias.LigarNavegacao(lista);
        return lista;
    }

    public static List<PluggyFatura> Faturas(Arquivo a) => a.Faturas.Select(f => new PluggyFatura
    {
        IdUser = 1,
        BillId = f.Id,
        ContaPluggyId = a.Conta.Id,
        ContaNome = a.Conta.Name,
        DataVencimento = f.DueDate,
        DataFechamento = f.BillClosingDate,
        ValorTotal = f.TotalAmount,
        ValorMinimo = f.MinimumPaymentAmount
    }).ToList();

    /// <summary>As duas fontes de pagamento, deduplicadas por (data, valor) — igual à importação.</summary>
    public static List<PluggyFaturaPagamento> Pagamentos(Arquivo a)
    {
        var classificador = Categorias.Classificador();
        var brutos = a.Faturas
            .SelectMany(f => f.Payments ?? [])
            .Select(p => (Data: p.PaymentDate.Date, Valor: Math.Abs(p.Amount)))
            .Concat(a.Transacoes
                .Where(t => classificador.EhPagamentoDeFatura(a.Conta.Type, t.Type == "CREDIT", t.Description, t.CategoryId))
                .Select(t => (Data: RegrasPluggy.ParaHorarioLocal(t.Date, Fuso).Date, Valor: Math.Abs(t.AmountInAccountCurrency ?? t.Amount))));

        return brutos
            .Where(p => p.Valor > 0)
            .Distinct()
            .Select(p => new PluggyFaturaPagamento { IdUser = 1, ContaPluggyId = a.Conta.Id, Data = p.Data, Valor = p.Valor, Origem = "teste" })
            .ToList();
    }

    public static List<FaturaResumo> Calcular(Arquivo a, List<Transacao> transacoes, decimal? limiteUsado = null) =>
        FaturaCalculadora.Calcular(
            Faturas(a),
            transacoes,
            Pagamentos(a),
            Hoje,
            limiteUsado is decimal l ? new Dictionary<string, decimal> { [a.Conta.Id] = l } : null);
}

/// <summary>As categorias de sistema com os mesmos Ids e tipos do banco (as três novas com Ids quaisquer).</summary>
internal static class Categorias
{
    public const int OutrasReceitas = 4;
    public const int Transporte = 5;
    public const int OutrasDespesas = 13;
    public const int InvestimentoAplicacao = 16;
    public const int InvestimentoResgate = 17;
    public const int PagamentoFatura = 18;
    public const int RecebimentoFatura = 19;
    public const int Estorno = 101;
    public const int TransferenciaPropriaSaida = 102;
    public const int TransferenciaPropriaEntrada = 103;

    public static readonly Dictionary<int, Categoria> Todas = new()
    {
        [OutrasReceitas] = new Categoria { Id = OutrasReceitas, Nome = "Outras Receitas", Tipo = false },
        [Transporte] = new Categoria { Id = Transporte, Nome = "Transporte", Tipo = true },
        [OutrasDespesas] = new Categoria { Id = OutrasDespesas, Nome = "Outras Despesas", Tipo = true },
        [InvestimentoAplicacao] = new Categoria { Id = InvestimentoAplicacao, Nome = "Investimento - Aplicação", Tipo = true, EhMovimentacaoInterna = true },
        [InvestimentoResgate] = new Categoria { Id = InvestimentoResgate, Nome = "Investimento - Resgate", Tipo = false, EhMovimentacaoInterna = true },
        [PagamentoFatura] = new Categoria { Id = PagamentoFatura, Nome = "Pagamento de Fatura", Tipo = true, EhMovimentacaoInterna = true },
        [RecebimentoFatura] = new Categoria { Id = RecebimentoFatura, Nome = "Recebimento de Fatura", Tipo = false, EhMovimentacaoInterna = true },
        [Estorno] = new Categoria { Id = Estorno, Nome = "Estornos e Reembolsos", Tipo = false },
        [TransferenciaPropriaSaida] = new Categoria { Id = TransferenciaPropriaSaida, Nome = "Transferência entre Contas - Saída", Tipo = true, EhMovimentacaoInterna = true },
        [TransferenciaPropriaEntrada] = new Categoria { Id = TransferenciaPropriaEntrada, Nome = "Transferência entre Contas - Entrada", Tipo = false, EhMovimentacaoInterna = true }
    };

    public static readonly CategoriasSistema Sistema = new(
        OutrasReceitas, OutrasDespesas, InvestimentoAplicacao, InvestimentoResgate,
        PagamentoFatura, RecebimentoFatura, Estorno, TransferenciaPropriaSaida, TransferenciaPropriaEntrada);

    public static ClassificadorPluggy Classificador(Dictionary<string, int>? categoriaPorComercio = null) =>
        new(Sistema, categoriaPorComercio ?? new Dictionary<string, int>(), Todas.ToDictionary(c => c.Key, c => c.Value.Tipo));

    public static void LigarNavegacao(IEnumerable<Transacao> transacoes)
    {
        foreach (var t in transacoes) t.IdCategoriaNavigation = Todas[t.IdCategoria];
    }
}
