using System;

namespace FinTrack.Models;

/// <summary>
/// Limites dos alertas, uma linha por usuário. Sem linha, valem os padrões
/// abaixo (os mesmos números que eram fixos no código).
/// </summary>
public class AlertaConfig
{
    public int IdUser { get; set; }

    /// <summary>Quantas compras no mesmo comércio, no mês, viram alerta.</summary>
    public int MinimoComprasMesmoComercio { get; set; } = 3;

    /// <summary>Quanto acima da média (em %) uma categoria precisa estar pra virar alerta.</summary>
    public int PercentualAcimaDaMedia { get; set; } = 30;

    /// <summary>Quantos meses anteriores entram na média.</summary>
    public int MesesParaMedia { get; set; } = 3;

    /// <summary>Avisa quando uma categoria chega a esse % da meta do Orçamento.</summary>
    public int PercentualOrcamento { get; set; } = 80;

    /// <summary>Avisa das faturas que vencem em até esses dias.</summary>
    public int DiasAvisoFatura { get; set; } = 5;

    /// <summary>Avisa quando o saldo projetado fica abaixo disso nos próximos 60 dias.</summary>
    public decimal SaldoMinimo { get; set; }

    public DateTime AtualizadoEm { get; set; }
}
