using System;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using RepoWorkshop.Models;

namespace RepoWorkshop.Views;

/// <summary>The main window: projects on the left, the selected project on the right, log and status at the bottom.</summary>
public partial class MainWindow : Window {
    /// <summary>
    /// How much of the saved title bar (in pixels from the window's top-left corner) must be on a screen to restore
    /// the position there; otherwise the window is centred.
    /// </summary>
    private static readonly PixelPoint TitleBarProbe = new(60, 12);

    /// <summary>The position while the window was last neither maximized nor minimized.</summary>
    private PixelPoint _normalPosition;

    /// <summary>The client size while the window was last neither maximized nor minimized.</summary>
    private Size _normalSize;

    /// <summary>Whether the window was maximized the last time it wasn't minimized.</summary>
    private bool _maximized;

    /// <summary>Whether a deferred <see cref="RecordNormalBounds"/> is queued.</summary>
    private bool _recordQueued;

    /// <summary>Builds the window and keeps the output log scrolled to the newest entry.</summary>
    public MainWindow() {
        InitializeComponent();
        if (LogList.Items is INotifyCollectionChanged items) {
            items.CollectionChanged += OnLogItemsChanged;
        }
        _normalSize = new Size(Width, Height);
        PositionChanged += OnPositionChanged;
    }

    /// <summary>
    /// Applies a saved placement before the window is shown. A position that is no longer on any screen (e.g. a
    /// monitor was disconnected) is dropped, and the window is centred with the saved size.
    /// </summary>
    public void RestorePlacement(WindowPlacement? placement) {
        if (placement is null || placement.Width <= 0 || placement.Height <= 0) {
            return;
        }
        PixelPoint position = new(placement.X, placement.Y);
        Screen? screen = Screens.ScreenFromPoint(position + TitleBarProbe);
        if (screen is not null) {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = position;
            _normalPosition = position;
        }

        // Keep the window within the screen it opens on (e.g. it was saved on a larger monitor).
        Screen? target = screen ?? Screens.Primary;
        double maxWidth = target is null ? double.MaxValue : target.WorkingArea.Width / target.Scaling;
        double maxHeight = target is null ? double.MaxValue : target.WorkingArea.Height / target.Scaling;
        Width = Math.Clamp(placement.Width, MinWidth, Math.Max(MinWidth, maxWidth));
        Height = Math.Clamp(placement.Height, MinHeight, Math.Max(MinHeight, maxHeight));
        _normalSize = new Size(Width, Height);
        if (placement.IsMaximized) {
            WindowState = WindowState.Maximized;
            _maximized = true;
        }
    }

    /// <summary>The current placement: the normal size and position, and whether the window is maximized.</summary>
    public WindowPlacement CapturePlacement() {
        if (WindowState == WindowState.Normal) {
            _normalPosition = Position;
            _normalSize = ClientSize;
        }
        return new WindowPlacement {
            X = _normalPosition.X,
            Y = _normalPosition.Y,
            Width = Math.Round(_normalSize.Width),
            Height = Math.Round(_normalSize.Height),
            IsMaximized = WindowState == WindowState.Maximized || (WindowState == WindowState.Minimized && _maximized),
        };
    }

    /// <summary>Tracks the normal size and the maximized state as the window changes.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState != WindowState.Minimized) {
            _maximized = WindowState == WindowState.Maximized;
        } else if (change.Property == ClientSizeProperty) {
            QueueRecordNormalBounds();
        }
    }

    /// <summary>
    /// Records the normal bounds once pending changes have settled. Maximizing reports the new size and position
    /// before the new state, so recording right away would save the maximized bounds as the normal ones.
    /// </summary>
    private void QueueRecordNormalBounds() {
        if (!_recordQueued) {
            _recordQueued = true;
            Dispatcher.UIThread.Post(RecordNormalBounds, DispatcherPriority.Background);
        }
    }

    /// <summary>Remembers the current size and position if the window is neither maximized nor minimized.</summary>
    private void RecordNormalBounds() {
        _recordQueued = false;
        if (WindowState == WindowState.Normal) {
            _normalPosition = Position;
            _normalSize = ClientSize;
        }
    }

    /// <summary>Tracks the normal position as the window moves.</summary>
    private void OnPositionChanged(object? sender, PixelPointEventArgs e) => QueueRecordNormalBounds();

    /// <summary>Scrolls the log to a newly added entry.</summary>
    private void OnLogItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) {
        if (e.Action == NotifyCollectionChangedAction.Add && LogList.ItemCount > 0) {
            LogList.ScrollIntoView(LogList.ItemCount - 1);
        }
    }
}
