using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using RepoWorkshop.ViewModels;

namespace RepoWorkshop.Views;

/// <summary>A repository: header actions and the Branches, Changes, History, Stashes and Issues tabs.</summary>
public partial class RepoView : UserControl {
    /// <summary>Smallest width the Changed files panel can be dragged to.</summary>
    private const double MinPanelWidth = 230;

    /// <summary>The view model whose changes are being followed.</summary>
    private RepoViewModel? _repo;

    /// <summary>Builds the view.</summary>
    public RepoView() {
        InitializeComponent();
        PanelSplitter.DragCompleted += OnSplitterDragCompleted;
    }

    /// <summary>Follows the new view model and lays out the panel column for it.</summary>
    protected override void OnDataContextChanged(System.EventArgs e) {
        base.OnDataContextChanged(e);
        if (_repo is not null) {
            _repo.PropertyChanged -= OnRepoPropertyChanged;
        }
        _repo = DataContext as RepoViewModel;
        if (_repo is not null) {
            _repo.PropertyChanged += OnRepoPropertyChanged;
        }
        UpdatePanelColumn();
    }

    /// <summary>
    /// Sizes the Changed files column: its saved width while the panel shows, zero (with the splitter gap) when it
    /// is hidden, so the tabs get the whole width.
    /// </summary>
    private void UpdatePanelColumn() {
        ColumnDefinition gap = Body.ColumnDefinitions[1];
        ColumnDefinition panel = Body.ColumnDefinitions[2];
        if (_repo is { ShowChangedFilesPanel: true }) {
            gap.Width = new GridLength(12);
            panel.MinWidth = MinPanelWidth;
            panel.Width = new GridLength(System.Math.Max(MinPanelWidth, _repo.ChangedFilesPanelWidth));
        } else {
            gap.Width = new GridLength(0);
            panel.MinWidth = 0;
            panel.Width = new GridLength(0);
        }
    }

    /// <summary>Re-lays out the panel column when it is shown or hidden.</summary>
    private void OnRepoPropertyChanged(object? sender, PropertyChangedEventArgs e) {
        if (e.PropertyName is nameof(RepoViewModel.ShowChangedFilesPanel)) {
            UpdatePanelColumn();
        }
    }

    /// <summary>Remembers the panel width the user dragged to.</summary>
    private void OnSplitterDragCompleted(object? sender, VectorEventArgs e) {
        if (_repo is not null) {
            _repo.ChangedFilesPanelWidth = System.Math.Round(Body.ColumnDefinitions[2].ActualWidth);
        }
    }
}
