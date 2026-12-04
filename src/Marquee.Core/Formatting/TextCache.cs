namespace Marquee.Core.Formatting;

/// <summary>
/// Guarda a última string entregue à plataforma. Só cria uma string nova quando o texto muda de fato,
/// então ticks que não alteram o texto exibido não alocam.
/// </summary>
internal sealed class TextCache
{
    public string Value { get; private set; } = string.Empty;

    /// <returns><c>true</c> se o texto mudou (e <see cref="Value"/> foi substituído).</returns>
    public bool TryUpdate(ReadOnlySpan<char> text)
    {
        if (text.SequenceEqual(Value.AsSpan())) return false;
        Value = new string(text);
        return true;
    }

    public void Set(string text) => Value = text;
}
