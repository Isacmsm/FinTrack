using System;

namespace FinTrack.Models;

/// <summary>Preferências do Planejamento, uma linha por usuário.</summary>
public class PlanejamentoConfig
{
    public int IdUser { get; set; }

    /// <summary>
    /// Quanto o usuário pretende gastar por mês com o que não é fixo
    /// (mercado, lazer, compras). Entra como saída em todo mês projetado.
    /// </summary>
    public decimal TetoGastosMensal { get; set; }

    public DateTime AtualizadoEm { get; set; }
}
