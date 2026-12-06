using System;
using Avalonia.Controls;
using Avalonia.Input;
using RepoWorkshop.ViewModels;

namespace RepoWorkshop.Views;

/// <summary>The Issues tab.</summary>
public partial class IssuesView : UserControl {
    /// <summary>Smallest width the issue list can be dragged to.</summary>
    private const double MinListWidth = 200;

    /// <summary>Builds the view.</summary>
    public IssuesView() {
        InitializeComponent();
        ListSplitter.DragCompleted += OnSplitterDragCompleted;
    }

    /// <summary>Restores the saved issue list width.</summary>
    protected override void OnDataContextChanged(EventArgs e) {
        base.OnDataContextChanged(e);
        if (DataContext is IssuesViewModel issues) {
            Body.ColumnDefinitions[0].Width = new GridLength(Math.Max(MinListWidth, issues.ListWidth));
        }
    }

    /// <summary>Remembers the list width the user dragged to.</summary>
    private void OnSplitterDragCompleted(object? sender, VectorEventArgs e) {
        if (DataContext is IssuesViewModel issues) {
            issues.ListWidth = Math.Round(Body.ColumnDefinitions[0].ActualWidth);
        }
    }
}
