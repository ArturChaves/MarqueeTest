# Marquee — motor de renderização

Motor de ticker de ativos (marquee) para plataformas de trading em **.NET MAUI no Windows e no Mac (Catalyst)**.

Este repositório tem **só o motor**: recebe cotações, decide o que mudou e anima a faixa. Não tem tela, página nem design final.

> **Dependências:** somente .NET, MAUI e APIs nativas das plataformas (WinUI 3/Windows App SDK, UIKit/Core Animation).
> Os testes usam MSTest e Microsoft.NET.Test.Sdk (Microsoft). Nenhuma lib de terceiros.

---

## Princípio de design

**O scroll nunca roda na UI thread.** Numa plataforma de trading, a UI thread é o recurso mais disputado (book, gráficos, boleta). Por isso:

| O que | Onde roda | Frequência |
|---|---|---|
| Scroll da faixa | **Compositor do SO** (Windows Composition / render server do Core Animation) | todo frame, custo 0 na UI thread |
| Destaque de tick (flash) | Compositor | por tick exibido |
| Recepção de ticks do feed | Thread do feed | o quanto chegar (lock de ns, sem alocação) |
| Troca de texto | UI thread | 1× por `FlushInterval` (padrão 250 ms), **só nos slots alterados** |

Esse é o mesmo padrão usado na web (`transform` animado pelo compositor do browser) e o recomendado pela Microsoft (animações independentes da UI thread) e pela Apple (Core Animation/render server).

---

## Estrutura

```
src/
  Marquee.Core/          net10.0 · sem MAUI · 100% testável
    MarqueeEngine.cs                orquestrador (API pública principal)
    MarqueeOptions.cs / MarqueeSymbol.cs / PriceDirection.cs
    Quotes/QuoteStore.cs            último preço por ativo + dirty bitset + coalescing
    Formatting/QuoteFormatter.cs    formata em Span<char>, zero alocação
    Formatting/TextCache.cs         só cria string quando o texto exibido muda
    Layout/MarqueeLayoutCalculator  largura fixa por slot (pior caso) + nº de cópias para o loop
    Rendering/IMarqueeRenderer.cs   contrato que cada plataforma implementa

  Marquee.Maui/          net10.0-windows / net10.0-maccatalyst
    MarqueeView.cs                  View MAUI (Engine, PixelsPerSecond, IsRunning, Appearance)
    MarqueeAppearance.cs            fontes/cores mínimas para medir e pintar
    Handlers/MarqueeHandler.cs      mapper compartilhado
    Handlers/MarqueeSession.cs      liga engine + renderer + timer de flush
    Hosting/                        builder.UseMarquee()
    Platforms/Windows/              CompositionMarqueeRenderer (WinUI + Microsoft.UI.Composition)
    Platforms/MacCatalyst/          CoreAnimationMarqueeRenderer (UIKit + CABasicAnimation)

tests/
  Marquee.Core.Tests/    MSTest — 53 casos, incluindo asserts de alocação zero
```

---

## Fluxo de dados

```
Feed (qualquer thread)
   │  engine.Post("PETR4", last, reference)      ← lock curto, sem alocação
   ▼
QuoteStore  ── último valor por slot + bit "sujo" (ticks repetidos se fundem)
   │
   │  IDispatcherTimer (UI thread, a cada FlushInterval)
   ▼
MarqueeEngine.Flush()
   ├─ conjunto de ativos mudou / layout inválido? → Rebuild (mede, monta, inicia loop)
   └─ Drain dos slots sujos → formata em Span → TextCache
          └─ texto mudou? → renderer.SetSlot(...)       (UI thread, barato)
          └─ preço mudou? → renderer.Flash(...)         (animação no compositor)

Renderer (plataforma)
   └─ StartLoop: translação 0 → -LoopWidth, linear, infinita, NO COMPOSITOR
```

### Decisões que importam para performance

1. **Largura fixa por slot.** O calculador reserva o pior caso (`MaxPriceIntegerDigits`, `MaxChangeIntegerDigits`). Mudar de `9,99` para `10,01` não reflui nada. Se um valor estourar a reserva, o engine reconstrói o layout uma vez.
2. **Coalescing.** 500 ticks de PETR4 entre dois flushes viram **uma** atualização visual.
3. **Nada de `INotifyPropertyChanged` / `ObservableCollection` por ativo.** Isso geraria um dispatch para a UI thread por tick.
4. **Zero alocação em regime.** `Post`, `Drain` e formatação não alocam (verificado por teste). String nova só quando o texto exibido muda, limitada pelo throttle.
5. **Velocidade e pausa sem reiniciar.** Windows: `AnimationController.PlaybackRate`/`Pause`. Mac: recria a animação a partir da fase lida na *presentation layer*, sem usar `layer.Speed` (que afetaria também o flash).
6. **Loop contínuo.** A lista é renderizada `Copies` vezes (calculado para sempre cobrir o viewport) e a faixa anda exatamente `LoopWidth`. O fim do ciclo é visualmente idêntico ao início.
7. **Ciclo de vida.** O timer só roda com a view numa janela. Ao sair, os elementos nativos são liberados e o feed continua sendo acumulado; ao voltar, reconstrói com os últimos preços.

---

## Uso

```csharp
// MauiProgram.cs
builder.UseMauiApp<App>().UseMarquee();
```

```csharp
var engine = new MarqueeEngine(new MarqueeOptions
{
    FlushInterval = TimeSpan.FromMilliseconds(250),
    PixelsPerSecond = 60,
});

engine.SetSymbols(
[
    new MarqueeSymbol("PETR4"),
    new MarqueeSymbol("VALE3"),
    new MarqueeSymbol("WINZ26", PriceDecimals: 0),
    new MarqueeSymbol("WDOZ26", PriceDecimals: 1),
]);

// No callback do feed, de qualquer thread:
engine.Post(symbol, lastPrice, previousClose);
// ou, direto do buffer do parser, sem criar string:
engine.Post(symbolSpan, lastPrice, previousClose);

// Na tela (quando houver):
var marquee = new MarqueeView { Engine = engine };
```

`SetSymbols` também é thread-safe e pode ser chamado quando a watchlist mudar.

---

## Build e testes

```bash
# Core + testes (qualquer SO)
dotnet test tests/Marquee.Core.Tests

# Ponte MAUI
dotnet build src/Marquee.Maui -f net10.0-windows10.0.19041.0   # no Windows
dotnet build src/Marquee.Maui -f net10.0-maccatalyst           # no Mac
```

> **Status de verificação:** o Core foi compilado com `TreatWarningsAsErrors` e os 53 testes passaram, incluindo os de alocação zero.
> O projeto MAUI passou por checagem de sintaxe, mas **ainda não foi compilado contra os SDKs de Windows/Mac**. O ambiente onde ele foi escrito não tem os workloads dessas plataformas. O primeiro passo no seu ambiente é compilar os dois TFMs e corrigir eventuais diferenças de binding.

---

## Validação pendente (spike da Fase 2)

Isto só se mede na máquina real:

- [ ] **Teste de estresse da UI thread:** bloquear o dispatcher (`Thread.Sleep(100)` em loop) e confirmar que o scroll continua liso nas duas plataformas. No Mac Catalyst isso é especialmente importante: há relatos antigos de AppKit congelando animações do Core Animation com a main thread bloqueada.
- [ ] Profiling: WPA/PerfView + `dotnet-counters` (Windows), Instruments → Time Profiler + Core Animation FPS (Mac).
- [ ] Mudança de DPI/monitor (Windows) e Retina/ProMotion 120 Hz (Mac).
- [ ] Soak test de um pregão inteiro: memória e contagem de views estáveis.

## Fora do escopo deste repositório

- Design visual final (fontes, cores e espaçamentos definitivos vêm do design system da plataforma).
- Interação (pausar no hover, clique para abrir o ativo).
- "Reduzir movimento" do SO: o host decide e chama `MarqueeView.IsRunning = false`.
- Mais de uma view por engine (multi-janela): hoje é 1:1. Para N janelas, crie um engine por view ou adicione fan-out de renderers.
