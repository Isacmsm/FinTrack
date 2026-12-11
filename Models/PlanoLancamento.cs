using System;

namespace FinTrack.Models;

/// <summary>
/// Entrada ou saída prevista pra um mês específico, que não se repete
/// (13º, IPVA, viagem, presente...). O que se repete todo mês é Recorrente.
/// </summary>
public class PlanoLancamento
{
    public int Id { get; set; }

    public int IdUser { get; set; }

    /// <summary>Sempre o dia 1 do mês.</summary>
    public DateTime Mes { get; set; }

    public string Descricao { get; set; } = null!;

    public decimal Valor { get; set; }

    /// <summary>true = saída, false = entrada.</summary>
    public bool Despesa { get; set; }

    public DateTime CriadoEm { get; set; }
}
