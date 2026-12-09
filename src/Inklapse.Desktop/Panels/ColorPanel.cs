using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// Foreground and background colour state with its UI: the overlapping swatches in the toolbox, the palette flyout
/// (fixed palette plus saved colours) and the full colour picker. Raises <see cref="ForegroundChanged"/> so the owner can apply it.
/// </summary>
public sealed class ColorPanel
{
    public const string DefaultForeground = "#161923";
    public const string DefaultBackground = "#FFFFFF";
    private const int MaxSavedColors = 32;
    private static readonly string[] Palette =
        { DefaultForeground, "#E6526B", "#F4A340", "#F6D85D", "#48B89C", "#538AED", "#A67AF5", "#FFFFFF", "#8B5A3C", "#F3A6C8" };
    private static readonly IBrush SwatchBorder = Brush.Parse("#A8AFBF");
    private static readonly IBrush Accent = Brush.Parse("#5148B7");

    private readonly Window owner;
    private readonly DrawingCanvas canvas;
    private readonly List<string> savedColors = SavedColors.Load();
    private readonly WrapPanel savedSwatches = new() { Margin = new Thickness(4) };
    private readonly Button foregroundSquare = Square(Brushes.White, DefaultForeground);
    private readonly Button backgroundSquare = Square(SwatchBorder, DefaultBackground);
    private readonly Border focusSwatch = new() { Width = 30, Height = 30, CornerRadius = new CornerRadius(5), Background = Brush.Parse(DefaultForeground) };
    private readonly Button saveButton = new() { Content = "Save color" };

    public ColorPanel(Window owner, DrawingCanvas canvas)
    {
        this.owner = owner;
        this.canvas = canvas;
        Foreground = DefaultForeground;
        Background = DefaultBackground;

        ToolboxSwatches = BuildToolboxSwatches();
        SwapButton = BuildSwapButton();
        FocusModeButton = BuildFocusModeButton();
        FlyoutBase.SetAttachedFlyout(foregroundSquare, new Flyout { Content = BuildFlyoutContent(), Placement = PlacementMode.Right });
        foregroundSquare.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(foregroundSquare);
        backgroundSquare.Click += async (_, _) => await ChooseBackground();
        canvas.ColorSampled += SetForeground;
    }

    public string Foreground { get; private set; }
    public string Background { get; private set; }

    /// <summary>The overlapping foreground/background squares shown in the toolbox.</summary>
    public Control ToolboxSwatches { get; }

    /// <summary>The small ⇄ button under the swatches.</summary>
    public Button SwapButton { get; }

    /// <summary>A large "Drawing color…" button for the focused-editing sidebar.</summary>
    public Button FocusModeButton { get; }

    public event Action<string>? ForegroundChanged;

    /// <summary>Raised when either the foreground or the background colour changes.</summary>
    public event Action? ColorsChanged;

    public void SetForeground(string color)
    {
        Foreground = color;
        foregroundSquare.Background = focusSwatch.Background = Brush.Parse(color);
        ForegroundChanged?.Invoke(color);
        ColorsChanged?.Invoke();
    }

    public void SetBackground(string color)
    {
        Background = color;
        backgroundSquare.Background = Brush.Parse(color);
        canvas.GradientEndColor = color;
        ColorsChanged?.Invoke();
    }

    public void Reset()
    {
        SetForeground(DefaultForeground);
        SetBackground(DefaultBackground);
    }

    public void Swap()
    {
        var previous = Foreground;
        SetForeground(Background);
        SetBackground(previous);
    }

    public async Task ChooseForeground()
    {
        if (await ColorPickerDialog.ShowHex(owner, Foreground) is { } hex) SetForeground(hex);
    }

    public async Task ChooseBackground()
    {
        if (await ColorPickerDialog.ShowHex(owner, Background) is { } hex) SetBackground(hex);
    }

    private static Button Square(IBrush border, string fill) =>
        new() { Width = 30, Height = 30, Padding = new Thickness(0), BorderThickness = new Thickness(2), BorderBrush = border, Background = Brush.Parse(fill) };

    private static Button Swatch(string color) =>
        new() { Width = 31, Height = 31, Margin = new Thickness(2), Padding = new Thickness(0), Background = Brush.Parse(color), BorderThickness = new Thickness(1), BorderBrush = SwatchBorder };

    private Control BuildToolboxSwatches()
    {
        var swatches = new Canvas { Width = 52, Height = 54, HorizontalAlignment = HorizontalAlignment.Center };
        Canvas.SetLeft(backgroundSquare, 19);
        Canvas.SetTop(backgroundSquare, 19);
        Canvas.SetLeft(foregroundSquare, 3);
        Canvas.SetTop(foregroundSquare, 3);
        swatches.Children.Add(backgroundSquare);
        swatches.Children.Add(foregroundSquare);
        ToolTip.SetTip(foregroundSquare, "Foreground colors and saved palette");
        ToolTip.SetTip(backgroundSquare, "Background color · click to choose");
        return swatches;
    }

    private Button BuildSwapButton()
    {
        var button = new Button
        {
            Content = "⇄", Width = 38, Height = 24, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 16, Foreground = Brush.Parse("#B9C1D0")
        };
        ToolTip.SetTip(button, "D resets colors; X swaps foreground and background");
        button.Click += (_, _) => Swap();
        return button;
    }

    private Button BuildFocusModeButton()
    {
        var button = new Button
        {
            Height = 64, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Accent,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { focusSwatch, new TextBlock { Text = "Drawing color…", FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } }
            }
        };
        button.Click += async (_, _) => await ChooseForeground();
        return button;
    }

    private Control BuildFlyoutContent()
    {
        var pick = new Button { Content = "Drawing color…", Background = Accent, FontWeight = FontWeight.SemiBold };
        pick.Click += async (_, _) => await ChooseForeground();
        saveButton.Click += (_, _) => SaveCurrent();
        ToolTip.SetTip(saveButton, "Keep this color across app upgrades");

        var palette = new UniformGrid { Columns = 4, Rows = 3, Margin = new Thickness(4) };
        foreach (var color in Palette)
        {
            var swatch = Swatch(color);
            ToolTip.SetTip(swatch, color);
            swatch.Click += (_, _) => SetForeground(color);
            palette.Children.Add(swatch);
        }
        RefreshSavedSwatches();

        return new StackPanel
        {
            Width = 240, Margin = new Thickness(8), Spacing = 8,
            Children =
            {
                new TextBlock { Text = "COLORS", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B7AFFA") },
                pick, saveButton, palette,
                new TextBlock { Text = "SAVED COLORS  ·  × TO REMOVE", FontSize = 14, Foreground = Brush.Parse("#9FA8BC") },
                savedSwatches
            }
        };
    }

    private void SaveCurrent()
    {
        if (savedColors.Contains(Foreground, StringComparer.OrdinalIgnoreCase)) return;
        if (savedColors.Count == MaxSavedColors) savedColors.RemoveAt(0);
        savedColors.Add(Foreground);
        if (!TryPersist(() => savedColors.Remove(Foreground))) return;
        saveButton.Content = "Save color";
        RefreshSavedSwatches();
    }

    private void Remove(string color)
    {
        savedColors.Remove(color);
        if (TryPersist(() => savedColors.Add(color))) RefreshSavedSwatches();
    }

    /// <summary>Writes the saved colours to disk; on failure runs <paramref name="undo"/> and shows "Save failed".</summary>
    private bool TryPersist(Action undo)
    {
        try { SavedColors.Save(savedColors); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            undo();
            saveButton.Content = "Save failed";
            return false;
        }
    }

    private void RefreshSavedSwatches()
    {
        savedSwatches.Children.Clear();
        foreach (var color in savedColors)
        {
            var swatch = Swatch(color);
            ToolTip.SetTip(swatch, color);
            swatch.Click += (_, _) => SetForeground(color);
            var remove = new Button { Content = "×", Width = 24, Height = 31, Margin = new Thickness(0, 2, 5, 2), Padding = new Thickness(0) };
            ToolTip.SetTip(remove, $"Remove {color} from saved colors");
            remove.Click += (_, _) => Remove(color);
            savedSwatches.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, remove } });
        }
    }
}
