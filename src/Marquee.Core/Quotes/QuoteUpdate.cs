namespace Marquee.Core.Quotes;

/// <summary>Último estado conhecido de um slot, copiado para fora do lock.</summary>
internal readonly record struct QuoteUpdate(int Slot, decimal Last, decimal Reference);
