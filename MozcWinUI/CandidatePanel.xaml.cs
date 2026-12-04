using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace MozcWinUI;

internal sealed record CandidateRow(int Id, string Value, string Shortcut, string Description, bool Selected);

public sealed partial class CandidatePanel : UserControl
{
    internal event Action<int>? CandidateSelected;
    internal event Action<int>? CandidateHighlighted;
    ScreenPoint _lastPointer;

    public CandidatePanel() => InitializeComponent();

    internal void ShowUsage(string title, string description)
    {
        UsageTitle.Text = title;
        UsageDescription.Text = description;
        Usage.Visibility = string.IsNullOrEmpty(title) && string.IsNullOrEmpty(description) ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void ShowCandidates(IReadOnlyList<CandidateRow> candidates, int total = 0, int focused = -1)
    {
        Rows.Children.Clear();
        GetCursorPos(out _lastPointer);
        Button? focusedButton = null;
        int rowNumber = 0;
        foreach (CandidateRow candidate in candidates)
        {
            ++rowNumber;
            Button button = new()
            {
                Tag = candidate.Id,
                IsTabStop = false,
                Style = (Style)Resources[candidate.Selected ? "SelectedCandidateButtonStyle" : "CandidateButtonStyle"],
            };
            if (candidate.Selected) focusedButton = button;
            AutomationProperties.SetName(button, candidate.Value);
            Grid row = new() { ColumnSpacing = 6, Padding = new Thickness(0, 2, 10, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border marker = new() { CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 4, 0, 4), Style = MarkerStyleSource.Style };
            marker.Visibility = candidate.Selected ? Visibility.Visible : Visibility.Collapsed;
            FontFamily font = new("Noto Sans JP");
            TextBlock shortcut = new() { Text = rowNumber.ToString(), FontFamily = font, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Style = DescriptionStyleSource.Style };
            TextBlock value = new() { Text = candidate.Value, FontFamily = font, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            TextBlock description = new() { Text = candidate.Description, FontFamily = font, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Style = DescriptionStyleSource.Style };
            Grid.SetColumn(shortcut, 1);
            Grid.SetColumn(value, 2);
            Grid.SetColumn(description, 3);
            row.Children.Add(marker);
            row.Children.Add(shortcut);
            row.Children.Add(value);
            row.Children.Add(description);
            button.Content = row;
            button.Click += OnCandidateClicked;
            button.PointerMoved += OnCandidatePointerMoved;
            Rows.Children.Add(button);
        }
        Footer.Visibility = total > candidates.Count && focused >= 0 ? Visibility.Visible : Visibility.Collapsed;
        PageText.Text = total > candidates.Count && focused >= 0 ? $"{focused + 1}/{total}" : "";
        if (focusedButton is not null)
        {
            Button target = focusedButton;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (Rows.Children.Contains(target)) target.StartBringIntoView();
            });
        }
    }

    void OnCandidateClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id }) CandidateSelected?.Invoke(id);
    }

    void OnCandidatePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!GetCursorPos(out ScreenPoint point) || (point.X == _lastPointer.X && point.Y == _lastPointer.Y)) return;
        _lastPointer = point;
        if (sender is Button { Tag: int id }) CandidateHighlighted?.Invoke(id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ScreenPoint { public int X; public int Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out ScreenPoint point);
}
