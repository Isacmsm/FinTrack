using System;

namespace FinTrack.Models;

/// <summary>
/// Último retrato de cada conta da Pluggy (GET /accounts). Hoje serve pra uma
/// coisa: no cartão de crédito, <see cref="Saldo"/> é o limite usado — tudo
/// que o cartão ainda deve (fatura fechada não paga, fatura aberta e parcelas
/// futuras). É o teto do que pode aparecer como atraso.
/// </summary>
public class PluggyConta
{
    public int Id { get; set; }

    public int IdUser { get; set; }

    public string ContaPluggyId { get; set; } = null!;

    public string? Nome { get; set; }

    /// <summary>"BANK" ou "CREDIT".</summary>
    public string? Tipo { get; set; }

    /// <summary>Conta corrente: saldo. Cartão: limite usado.</summary>
    public decimal Saldo { get; set; }

    /// <summary>UTC.</summary>
    public DateTime AtualizadoEm { get; set; }
}
