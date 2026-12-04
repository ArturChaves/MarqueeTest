using System.Collections.Frozen;
using System.Numerics;

namespace Marquee.Core.Quotes;

/// <summary>
/// Armazena o último preço de cada ativo e marca quais mudaram desde o último <see cref="Drain"/>.
/// </summary>
/// <remarks>
/// <para>
/// Escrita (<see cref="Post(string, decimal, decimal)"/>) pode vir de qualquer thread do feed.
/// Leitura (<see cref="Drain"/> / <see cref="Snapshot"/>) é feita pela UI thread na cadência do flush.
/// </para>
/// <para>
/// Coalescing: se chegarem N ticks do mesmo ativo entre dois flushes, só o último é aplicado.
/// Isso desacopla a taxa do feed (milhares/s) da taxa de atualização visual (~4/s).
/// </para>
/// <para>
/// Sincronização com um único <see cref="Lock"/>: a seção crítica é de poucos nanossegundos
/// (lookup em dicionário congelado + escrita de 2 decimals + 1 bit), então a contenção é desprezível
/// mesmo com milhares de ticks/s, e evita leituras rasgadas de <see cref="decimal"/> (16 bytes, não atômico).
/// Nenhum caminho de Post/Drain aloca memória.
/// </para>
/// </remarks>
internal sealed class QuoteStore
{
    private readonly Lock _gate = new();

    private FrozenDictionary<string, int> _index = null!;
    private FrozenDictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> _spanIndex;
    private Slot[] _slots = [];
    private ulong[] _dirty = [];
    private int _generation;

    public QuoteStore() => Reset([]);

    /// <summary>Geração atual do conjunto de ativos. Muda a cada <see cref="Reset"/>.</summary>
    public int Generation
    {
        get { lock (_gate) return _generation; }
    }

    /// <summary>Quantidade de ativos do conjunto atual.</summary>
    public int Count
    {
        get { lock (_gate) return _slots.Length; }
    }

    /// <summary>Troca o conjunto de ativos. Descarta preços anteriores.</summary>
    /// <returns>A nova geração.</returns>
    public int Reset(IReadOnlyList<MarqueeSymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);

        // Construído fora do lock: é a parte cara e não depende do estado atual.
        var map = new Dictionary<string, int>(symbols.Count, StringComparer.Ordinal);
        for (int i = 0; i < symbols.Count; i++)
        {
            var symbol = symbols[i] ?? throw new ArgumentException("Lista contém item nulo.", nameof(symbols));
            if (!map.TryAdd(symbol.Symbol, i))
                throw new ArgumentException($"Símbolo duplicado: {symbol.Symbol}", nameof(symbols));
        }

        var frozen = map.ToFrozenDictionary(StringComparer.Ordinal);
        var spanIndex = frozen.GetAlternateLookup<ReadOnlySpan<char>>();
        var slots = new Slot[symbols.Count];
        var dirty = new ulong[(symbols.Count + 63) >> 6];

        lock (_gate)
        {
            _index = frozen;
            _spanIndex = spanIndex;
            _slots = slots;
            _dirty = dirty;
            return ++_generation;
        }
    }

    /// <summary>Registra um tick. Thread-safe e sem alocação.</summary>
    /// <returns><c>false</c> se o ativo não faz parte do conjunto atual.</returns>
    public bool Post(string symbol, decimal last, decimal reference)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        lock (_gate)
        {
            if (!_index.TryGetValue(symbol, out int slot)) return false;
            Write(slot, last, reference);
            return true;
        }
    }

    /// <summary>
    /// Registra um tick a partir de um span (ex.: direto do buffer do parser do feed), sem criar string.
    /// </summary>
    public bool Post(ReadOnlySpan<char> symbol, decimal last, decimal reference)
    {
        lock (_gate)
        {
            if (!_spanIndex.TryGetValue(symbol, out int slot)) return false;
            Write(slot, last, reference);
            return true;
        }
    }

    /// <summary>
    /// Copia os slots alterados para <paramref name="destination"/> e limpa as marcas.
    /// Se o destino for menor que o número de alterações, o restante fica para o próximo drain.
    /// </summary>
    public int Drain(Span<QuoteUpdate> destination, out int generation)
    {
        lock (_gate)
        {
            generation = _generation;
            int written = 0;
            var dirty = _dirty;

            for (int word = 0; word < dirty.Length && written < destination.Length; word++)
            {
                ulong bits = dirty[word];
                while (bits != 0 && written < destination.Length)
                {
                    int slot = (word << 6) + BitOperations.TrailingZeroCount(bits);
                    ref readonly Slot s = ref _slots[slot];
                    destination[written++] = new QuoteUpdate(slot, s.Last, s.Reference);
                    bits &= bits - 1; // limpa o bit menos significativo
                }

                dirty[word] = bits;
            }

            return written;
        }
    }

    /// <summary>
    /// Copia todos os slots que já têm cotação (usado ao reconstruir o layout) e limpa as marcas.
    /// </summary>
    public int Snapshot(Span<QuoteUpdate> destination, out int generation)
    {
        lock (_gate)
        {
            generation = _generation;
            int written = 0;
            for (int i = 0; i < _slots.Length && written < destination.Length; i++)
            {
                ref readonly Slot s = ref _slots[i];
                if (s.HasValue) destination[written++] = new QuoteUpdate(i, s.Last, s.Reference);
            }

            Array.Clear(_dirty);
            return written;
        }
    }

    private void Write(int slot, decimal last, decimal reference)
    {
        ref Slot s = ref _slots[slot];
        s.Last = last;
        s.Reference = reference;
        s.HasValue = true;
        _dirty[slot >> 6] |= 1UL << (slot & 63);
    }

    private struct Slot
    {
        public decimal Last;
        public decimal Reference;
        public bool HasValue;
    }
}
