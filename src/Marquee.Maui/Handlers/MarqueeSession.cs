using Microsoft.Maui.Dispatching;
using Marquee.Core;
using Marquee.Core.Rendering;

namespace Marquee.Maui.Handlers;

/// <summary>
/// Liga engine + renderer + timer de flush, independente de plataforma.
/// O timer só roda enquanto a view está anexada a uma janela, com engine e renderer presentes.
/// </summary>
internal sealed class MarqueeSession
{
    private MarqueeEngine? _engine;
    private IMarqueeRenderer? _renderer;
    private IDispatcherTimer? _timer;
    private bool _attached;
    private double _speed = 60;
    private bool _running = true;
    private double _viewportWidth;
    private double _viewportHeight;

    public void SetEngine(MarqueeEngine? engine)
    {
        if (ReferenceEquals(engine, _engine)) return;
        _engine?.Detach();
        _engine = engine;
        Wire();
    }

    public void SetRenderer(IMarqueeRenderer? renderer)
    {
        if (ReferenceEquals(renderer, _renderer)) return;
        _engine?.Detach();
        _renderer = renderer;
        Wire();
    }

    /// <summary>A view entrou numa janela visível.</summary>
    public void Attach(IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (_timer is null)
        {
            _timer = dispatcher.CreateTimer();
            _timer.IsRepeating = true;
            _timer.Tick += OnTick;
        }

        _attached = true;
        Wire();
    }

    /// <summary>A view saiu da janela: para o timer e libera os elementos nativos. O feed continua acumulando.</summary>
    public void Detach()
    {
        _attached = false;
        _timer?.Stop();
        _engine?.Detach();
    }

    public void SetSpeed(double pixelsPerSecond)
    {
        _speed = pixelsPerSecond;
        _engine?.SetSpeed(pixelsPerSecond);
    }

    public void SetRunning(bool running)
    {
        _running = running;
        _engine?.SetRunning(running);
    }

    public void SetViewport(double width, double height)
    {
        _viewportWidth = width;
        _engine?.SetViewportWidth(width);

        // Altura muda a posição vertical do texto: reconstrói.
        if (height != _viewportHeight)
        {
            _viewportHeight = height;
            _engine?.InvalidateLayout();
        }
    }

    public void InvalidateLayout() => _engine?.InvalidateLayout();

    private void Wire()
    {
        if (_engine is null || _renderer is null || !_attached || _timer is null)
        {
            _timer?.Stop();
            return;
        }

        _engine.SetSpeed(_speed);
        _engine.SetRunning(_running);
        _engine.SetViewportWidth(_viewportWidth);
        _engine.Attach(_renderer);

        _timer.Interval = _engine.Options.FlushInterval;
        _timer.Start();
        _engine.Flush(); // primeira construção sem esperar o primeiro tick
    }

    private void OnTick(object? sender, EventArgs e) => _engine?.Flush();
}
