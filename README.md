# Marquee

Ticker de ativos para **.NET MAUI no Windows e no Mac Catalyst**, com foco em não impactar a UI thread.
Somente MAUI e APIs nativas, sem bibliotecas externas.

## Como funciona

| O que | Onde roda | Frequência |
|---|---|---|
| Scroll da faixa | **Compositor do SO**: Windows Composition (`Translation.X`) / Core Animation (`transform.translation.x`) | todo frame, sem custo na UI thread |
| Leitura de preços | UI thread, via `QuoteProvider` (o cache do app) | a cada `RefreshInterval` (500 ms) |
| Troca de texto | UI thread | só nos ativos cujo valor exibido mudou |
| Medição e criação dos textos | UI thread | só quando ativos, formato, velocidade ou altura mudam |

Decisões que sustentam a performance:

- **Animação iniciada uma vez.** O loop é uma translação linear infinita de `0` até `-larguraDaLista`. A lista é desenhada 2 ou mais vezes lado a lado, então o fim do ciclo é idêntico ao início.
- **Largura fixa por campo.** O pior caso (`888.888,89` / `-888,88%`) é medido uma vez. Trocar `9,99` por `10,01` nunca reorganiza a faixa.
- **Containers sem layout.** O Windows usa `Canvas` e o Mac usa frames fixos. Trocar o texto de um ativo não remede os vizinhos.
- **Dígitos tabulares.** O Windows usa Segoe UI e o Mac usa `MonospacedDigitSystemFont`.
- **Nada roda fora da tela.** Timer e elementos nativos existem só enquanto a view está carregada. Redimensionar a janela só reconstrói se a altura mudar ou se a faixa deixar de cobrir a largura.

## Arquivos

```
src/Marquee/
  MarqueeView.cs                                       View MAUI + MarqueeQuote
  MarqueeHandler.cs                                    layout, refresh, detecção de mudança (compartilhado)
  Platforms/Windows/MarqueeHandler.Windows.cs          TextBlocks + animação de composição
  Platforms/MacCatalyst/MarqueeHandler.MacCatalyst.cs  UILabels + CABasicAnimation
```

## Uso

```csharp
// MauiProgram.cs
builder.ConfigureMauiHandlers(h => h.AddHandler<MarqueeView, MarqueeHandler>());
```

```csharp
var marquee = new MarqueeView
{
    Symbols = ["PETR4", "VALE3", "ITUB4"],
    QuoteProvider = symbol => priceCache.TryGet(symbol, out var q)
        ? new MarqueeQuote(q.Last, q.ChangePercent)
        : null,
};
```

O `QuoteProvider` é chamado na UI thread, uma vez por ativo a cada refresh. Ele precisa ser uma consulta barata e sem bloqueio no cache.

## Status

O projeto passou por checagem de sintaxe, mas **ainda não foi compilado contra os SDKs de Windows/Mac**. Primeiro passo:

```bash
dotnet build src/Marquee -f net10.0-windows10.0.19041.0   # Windows
dotnet build src/Marquee -f net10.0-maccatalyst           # Mac
```

## A validar na máquina real

- [ ] Travar a UI thread (`Thread.Sleep(100)` em loop no dispatcher) e confirmar que o scroll segue liso nas duas plataformas.
- [ ] Profiling: WPA/PerfView (Windows), Instruments → Time Profiler + Core Animation FPS (Mac).
- [ ] Troca de monitor/DPI (Windows), ProMotion 120 Hz (Mac).
