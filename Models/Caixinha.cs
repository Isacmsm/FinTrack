using System;

namespace FinTrack.Models;

/// <summary>
/// Dinheiro separado pra um objetivo (reserva de emergência, viagem...),
/// com quanto o usuário pretende guardar por mês. Usado só pelo
/// Planejamento: o saldo é informado pelo usuário porque a Pluggy não diz
/// qual posição de investimento pertence a qual caixinha.
/// </summary>
public class Caixinha
{
    public int Id { get; set; }

    public int IdUser { get; set; }

    public string Nome { get; set; } = null!;

    /// <summary>Quanto já está guardado hoje.</summary>
    public decimal SaldoAtual { get; set; }

    /// <summary>Quanto o usuário pretende guardar por mês.</summary>
    public decimal AporteMensal { get; set; }

    /// <summary>Valor a juntar. Null = sem meta (aporta sempre).</summary>
    public decimal? ValorMeta { get; set; }

    /// <summary>Até quando quer juntar o valor da meta (opcional).</summary>
    public DateTime? DataAlvo { get; set; }

    public bool Ativa { get; set; } = true;

    public DateTime CriadoEm { get; set; }
}
