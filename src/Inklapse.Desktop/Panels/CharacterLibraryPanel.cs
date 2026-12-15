using Avalonia.Platform.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The character library: rigs saved from the parts you select (with their parent links, joints and animation), kept between animations. Drop a
/// character into any scene, and lay its saved clips (walk, wave, ...) onto it at the playhead, at any speed, direction and repeat count.
/// </summary>
public sealed class CharacterLibraryPanel : Border
{
    private static string LibraryPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "characters.json");

    private readonly DrawingCanvas canvas;
    private Character[] library = CharacterLibrary.Load(LibraryPath);
    private readonly ListBox characters = new() { MinWidth = 230 };
    private readonly ListBox clips = new() { MinHeight = 120 };
    private readonly TextBlock title = new() { FontSize = 20, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock detail = new() { FontSize = 14, Foreground = Brush.Parse("#A8AFBF"), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { FontSize = 14, Foreground = Brush.Parse("#B7AFFA"), TextWrapping = TextWrapping.Wrap };
    private readonly TextBox characterName = new() { PlaceholderText = "Name for the new character", MinWidth = 200 };
    private readonly TextBox clipName = new() { PlaceholderText = "Name for the new clip", MinWidth = 160 };
    private readonly NumericUpDown speed = new() { Minimum = 0.25m, Maximum = 4, Increment = 0.25m, Value = 1, FormatString = "0.##", Width = 110 };
    private readonly NumericUpDown repeats = new() { Minimum = 1, Maximum = 50, Increment = 1, Value = 1, FormatString = "0", Width = 110 };
    private readonly CheckBox reversed = new() { Content = "Play backwards" };
    private readonly Button place = new() { Content = "Place in scene" };
    private readonly Button deleteCharacter = new() { Content = "Delete character" };
    private readonly Button apply = new() { Content = "Apply clip to selection" };
    private readonly Button deleteClip = new() { Content = "Delete clip" };
    private readonly Button saveCharacter = new() { Content = "Save selection as character" };
    private readonly Button saveClip = new() { Content = "Save selection's animation as clip" };
    private readonly Button import = new() { Content = "Import characters…" };
    private readonly Button savePose = new() { Content = "Save selection's pose at the playhead" };

    public CharacterLibraryPanel(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        Background = Brush.Parse("#2B2B2B");

        // One tall column, so it fits a docked panel of any width.
        characters.MinWidth = 0;
        characters.Height = 130;
        clips.Height = 110;
        characterName.MinWidth = 0;
        characterName.HorizontalAlignment = HorizontalAlignment.Stretch;
        clipName.MinWidth = 0;
        clipName.HorizontalAlignment = HorizontalAlignment.Stretch;
        // Three tabs instead of one long scroll: the face tools, the saved characters and clips, and saving.
        var faceColumn = new StackPanel { Spacing = 10, Margin = new Thickness(10) };
        var libraryColumn = new StackPanel { Spacing = 10, Margin = new Thickness(10) };
        var saveColumn = new StackPanel { Spacing = 10, Margin = new Thickness(10) };
        libraryColumn.Children.Add(characters);
        libraryColumn.Children.Add(Wrapped(import));
        libraryColumn.Children.Add(title);
        libraryColumn.Children.Add(detail);
        libraryColumn.Children.Add(Wrapped(place, deleteCharacter));
        var styleBox = new ComboBox { ItemsSource = FaceParts.Styles, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var viewBox = new ComboBox { ItemsSource = FaceViews.All, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var headTiles = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 8 };
        string View() => viewBox.SelectedItem as string ?? FaceViews.Front;
        // A gallery of every drawing in the chosen style: pick the exact one to place, and see it before you do.
        var gallery = new StackPanel { Spacing = 8 };
        void ShowStyle()
        {
            gallery.Children.Clear();
            var style = styleBox.SelectedItem as string ?? "";
            foreach (var feature in FaceParts.Features)
            {
                if (FaceParts.Find(feature, style, View()) is not { } set || !FaceParts.Has(feature, style)) continue;
                var tiles = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
                for (var i = 0; i < set.Variants.Length; i++)
                {
                    var index = i;
                    var tile = new Button { Content = FaceTile(set, i), Padding = new Thickness(2), Background = Brushes.Transparent };
                    ToolTip.SetTip(tile, $"{set.Variants[i].Name} {set.Name.ToLowerInvariant()}");
                    tile.Click += (_, _) =>
                    {
                        canvas.BeginFacePlacement(set, index);
                        var noun = FaceParts.Plural(set.Name).ToLowerInvariant();
                        status.Text = canvas.PlacingFace == null ? "Could not start placing that." : set.View != FaceViews.Front
                            ? $"Move over the head to preview. The {noun} snap to the {set.View} position, so just choose the height, then click. Esc or right-click cancels."
                            : set.Pair
                            ? $"Move over the head to preview, then click where the {noun} go on one side. The other side mirrors. Esc or right-click cancels."
                            : $"Move over the head to preview, then click where the {noun} goes. Esc or right-click cancels.";
                    };
                    tiles.Children.Add(tile);
                }
                gallery.Children.Add(new TextBlock { Text = FaceParts.Plural(set.Name), FontWeight = FontWeight.SemiBold, FontSize = 14, Foreground = Brush.Parse("#C9CFDD") });
                gallery.Children.Add(tiles);
            }
        }
        styleBox.SelectionChanged += (_, _) => ShowStyle();
        ShowStyle();
        void ShowHeads()
        {
            headTiles.Children.Clear();
            foreach (var shape in HeadShapes.ForView(View()))
            {
                var captured = shape.Name;
                var label = View() == FaceViews.Front ? shape.Name : shape.Name[..^(View().Length + 1)];
                var tile = new Button
                {
                    Content = new StackPanel { Spacing = 2, Children = { HeadTile(shape, View()), new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brush.Parse("#C9CFDD") } } },
                    Padding = new Thickness(4), Background = Brushes.Transparent
                };
                ToolTip.SetTip(tile, $"Add a {label.ToLowerInvariant()} head" + (View() == FaceViews.Front ? "" : $" ({View()})"));
                tile.Click += (_, _) => status.Text = canvas.AddHead(captured);
                headTiles.Children.Add(tile);
            }
        }
        viewBox.SelectionChanged += (_, _) => { ShowHeads(); ShowStyle(); };
        ShowHeads();
        var faceButtons = gallery;
        canvas.FacePlacementEnded += message => status.Text = message;
        faceColumn.Children.Add(Section("View", "Which way the head faces. Heads and face parts below are drawn for this view, and parts snap to the right spot on a turned head.", viewBox));
        faceColumn.Children.Add(Section("Start a character", "Faces hang from a head. Click a shape to add it (or draw your own), then place eyes, brows and a mouth on it. Click again for a second character.", headTiles));
        faceColumn.Children.Add(Section("Colors", "Recolor the selected face (or every face when nothing is selected) in one click.",
            ColorRow("Hair", DrawingCanvas.FaceColorPart.Hair, new[] { "#2B2B33", "#5B3A29", "#8A5A3C", "#C9A24B", "#E8D8A0", "#B33A3A", "#E5679A", "#5F8BE0", "#8E6AD8", "#E8E8F0" }),
            ColorRow("Skin", DrawingCanvas.FaceColorPart.Skin, new[] { "#FBDCC6", "#F4D2B8", "#E8B98F", "#C68E5F", "#8D5A3B", "#5A3A28", "#9ED8A6", "#A9C7F2" }),
            ColorRow("Eyes", DrawingCanvas.FaceColorPart.Eyes, new[] { "#4F86D6", "#3FB07A", "#9A6FE0", "#E08A2B", "#C8394F", "#2FB0B0", "#E05C9E", "#8D95AD", "#7A4B2A", "#2B2B33" })));
        faceColumn.Children.Add(Section("Face parts", "Pick a drawing, move over the head to preview, then click to place it. It hangs from the part you click.", styleBox, faceButtons));
        var animateColumn = new StackPanel { Spacing = 10, Margin = new Thickness(10) };
        animateHost = animateColumn;
        libraryColumn.Children.Add(Section("Clips", "Select the character on the canvas, put the playhead where a motion should start, then apply a clip.",
            clips, Wrapped(Labelled("Speed", speed), Labelled("Repeat", repeats), reversed), Wrapped(apply, deleteClip)));
        saveColumn.Children.Add(Section("Save from the selection", "Animate the selected parts with Auto-key, or pose them, then save to the character chosen above. Parts are matched by name.",
            clipName, Wrapped(saveClip), Wrapped(savePose)));
        saveColumn.Children.Add(Section("New character", "Select the parts of a rig on the canvas (a group selects all its parts), name it and save. Parent links, pivots and any animation come with it.",
            characterName, Wrapped(saveCharacter)));
        static ScrollViewer Scrolled(Control content) => new() { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var tabs = new TabControl
        {
            FontSize = 14,
            ItemsSource = new[]
            {
                new TabItem { Header = "Face", Content = Scrolled(faceColumn) },
                new TabItem { Header = "Animate", Content = Scrolled(animateColumn) },
                new TabItem { Header = "Characters", Content = Scrolled(libraryColumn) },
                new TabItem { Header = "Save", Content = Scrolled(saveColumn) }
            }
        };
        status.Margin = new Thickness(10, 4, 10, 6);
        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        root.Children.Add(tabs);
        Grid.SetRow(status, 1);
        root.Children.Add(status);
        Child = root;

        characters.SelectionChanged += (_, _) => ShowCharacter();
        import.Click += async (_, _) => await Import();
        place.Click += (_, _) => Place();
        deleteCharacter.Click += (_, _) => DeleteCharacter();
        saveCharacter.Click += (_, _) => SaveCharacter();
        saveClip.Click += (_, _) => SaveClip();
        savePose.Click += (_, _) => SavePose();
        apply.Click += (_, _) => ApplyClip();
        deleteClip.Click += (_, _) => DeleteClip();
        clips.SelectionChanged += (_, _) => RefreshButtons();
        // Buttons follow what is selected on the canvas.
        canvas.DrawingChanged += RefreshButtons;
        canvas.DrawingChanged += RefreshAnimate;
        AttachedToVisualTree += (_, _) => { RefreshButtons(); RefreshAnimate(); };
        Refill(null);
    }

    private static string ExpressionsPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "expressions.json");
    private Expression[] savedExpressions = ExpressionLibrary.Load(ExpressionsPath);
    private readonly TextBox expressionName = new() { PlaceholderText = "Name for this look", MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    /// <summary>A row of color swatches (and a custom picker) that recolors one part of the face.</summary>
    private Control ColorRow(string title, DrawingCanvas.FaceColorPart part, string[] swatches)
    {
        var swatchPanel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 5, LineSpacing = 5 };
        foreach (var hex in swatches)
        {
            var color = hex;
            var swatch = new Button
            {
                Width = 26, Height = 26, MinWidth = 26, MinHeight = 26, Padding = new Thickness(0), CornerRadius = new CornerRadius(13),
                Background = Brush.Parse(color), BorderBrush = Brush.Parse("#00000055"), BorderThickness = new Thickness(1)
            };
            ToolTip.SetTip(swatch, color);
            swatch.Click += (_, _) => status.Text = canvas.SetFaceColor(part, color);
            swatchPanel.Children.Add(swatch);
        }
        var custom = new Button { Content = "Custom…", Height = 26, Padding = new Thickness(8, 0), FontSize = 12 };
        custom.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, swatches[0]) is { } picked) status.Text = canvas.SetFaceColor(part, picked);
        };
        swatchPanel.Children.Add(custom);
        var column = new StackPanel { Spacing = 4 };
        column.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#C9CFDD") });
        column.Children.Add(swatchPanel);
        return column;
    }

    private StackPanel animateHost = null!;
    private string animateSignature = "";
    private readonly NumericUpDown holdTicks = new() { Minimum = 0, Maximum = 400, Increment = 1, Value = 0, FormatString = "0", Width = 110 };
    private readonly NumericUpDown blinkTicks = new() { Minimum = 1, Maximum = 12, Increment = 1, Value = 2, FormatString = "0", Width = 110 };
    private readonly NumericUpDown blinkEvery = new() { Minimum = 0, Maximum = 400, Increment = 5, Value = 0, FormatString = "0", Width = 110 };
    private readonly NumericUpDown talkLength = new() { Minimum = 4, Maximum = 400, Increment = 4, Value = 16, FormatString = "0", Width = 110 };
    private readonly NumericUpDown talkBeat = new() { Minimum = 1, Maximum = 12, Increment = 1, Value = 2, FormatString = "0", Width = 110 };
    private readonly Dictionary<string, int> switchChoice = new();

    /// <summary>
    /// The Animate tab shows only what the face in scope can do: expressions it can make, Blink when it has eyes, Talk when it has a mouth,
    /// and a drawing switcher for each feature it has. It rebuilds itself when the face or the selection changes.
    /// </summary>
    private void PersistExpressions()
    {
        try { ExpressionLibrary.Save(ExpressionsPath, savedExpressions); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "Could not save the expressions file: " + ex.Message; }
    }

    private void RefreshAnimate()
    {
        var features = canvas.FaceFeaturesInScope();
        var signature = string.Join("|", features.Select(f => f.Feature + ":" + string.Join(",", f.Drawings))) + "#" + string.Join(",", savedExpressions.Select(e => e.Name));
        if (signature == animateSignature) return;
        animateSignature = signature;
        animateHost.Children.Clear();
        if (features.Count == 0)
        {
            animateHost.Children.Add(new TextBlock
            {
                Text = "No face parts to animate yet. On the Face tab add a head, then place eyes, brows and a mouth. The actions for them appear here.",
                TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#A8AFBF"), FontSize = 14
            });
            return;
        }
        IReadOnlyList<string> Drawings(string feature) => features.FirstOrDefault(f => f.Feature == feature)?.Drawings ?? Array.Empty<string>();
        // The quick start: one click each, no setup.
        var canBlink = features.Any(f => f.Feature == "Eye" && f.Drawings.Any(d => d.Contains("Closed", StringComparison.OrdinalIgnoreCase)));
        var canTalk = features.Any(f => f.Feature == "Mouth" && f.Drawings.Any(d => Expressions.OpenMouths.Contains(d, StringComparer.OrdinalIgnoreCase)));
        var quick = new List<Control>();
        if (canBlink)
        {
            var quickBlink = new Button { Content = "Make them blink" };
            quickBlink.Click += (_, _) => status.Text = canvas.QuickBlink();
            quick.Add(quickBlink);
        }
        if (canTalk)
        {
            var quickTalk = new Button { Content = "Make it talk" };
            quickTalk.Click += (_, _) => status.Text = canvas.QuickTalk();
            quick.Add(quickTalk);
        }
        animateHost.Children.Add(Section("Quick start", "Place eyes and a mouth on a head, then click. Blinking runs through the whole animation; talking starts at the playhead. Then press Play to watch.", Wrapped(quick.ToArray())));

        var turnView = new ComboBox { ItemsSource = FaceViews.All, SelectedIndex = 1, MinWidth = 120 };
        var turn = new Button { Content = "Add turned frame" };
        turn.Click += (_, _) => status.Text = canvas.TurnTo(turnView.SelectedItem as string ?? FaceViews.Front);
        animateHost.Children.Add(Section("Turn the head", "Adds a frame after this one with the selected character redrawn facing another way, keeping each part's drawing, height and colors. Do it again for each step of a turn (front, 3/4, side) and play.",
            Wrapped(turnView, turn)));

        var expressionButtons = new List<Control>();
        foreach (var expression in Expressions.All.Concat(savedExpressions))
        {
            if (!expression.Parts.Any(part => Expressions.Choose(Drawings(part.Feature), part.Prefer) != null)) continue;
            var captured = expression;
            var saved = savedExpressions.Contains(expression);
            var button = new Button { Content = saved ? "★ " + expression.Name : expression.Name };
            if (saved)
            {
                var menu = new ContextMenu();
                var delete = new MenuItem { Header = "Delete this saved look" };
                delete.Click += (_, _) => { savedExpressions = ExpressionLibrary.Without(savedExpressions, captured.Name); PersistExpressions(); animateSignature = ""; RefreshAnimate(); };
                menu.Items.Add(delete);
                button.ContextMenu = menu;
                ToolTip.SetTip(button, "Your saved look. Right-click to delete it.");
            }
            button.Click += (_, _) => status.Text = canvas.ApplyExpression(captured, (int)(holdTicks.Value ?? 0));
            expressionButtons.Add(button);
        }
        animateHost.Children.Add(Section("Expressions", "Set the eyes, brows and mouth together at the playhead.", Wrapped(expressionButtons.ToArray())));

        // Everything else, for when the quick start is not enough.
        var more = new StackPanel { Spacing = 10, Margin = new Thickness(0, 6, 0, 0) };
        more.Children.Add(new TextBlock { Text = "Put the playhead where it should happen. Each action works on the selected face, or every face when nothing is selected.", TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#A8AFBF"), FontSize = 13 });
        more.Children.Add(Wrapped(Labelled("Return after (ticks, 0 = stay)", holdTicks)));
        var saveLook = new Button { Content = "Save the current look" };
        saveLook.Click += (_, _) =>
        {
            var look = canvas.CaptureExpression(expressionName.Text ?? "");
            if (look == null) { status.Text = "Name the look first, and make sure the face has eyes, brows or a mouth."; return; }
            savedExpressions = ExpressionLibrary.With(savedExpressions, look);
            PersistExpressions();
            expressionName.Text = "";
            status.Text = $"Saved \"{look.Name}\". It is in the Expressions list with a star.";
            animateSignature = "";
            RefreshAnimate();
        };
        if (expressionName.Parent is Panel oldParent) oldParent.Children.Remove(expressionName);
        more.Children.Add(Section("Save a look", "Set a face the way you like (use Switch a drawing), then save it to reuse it.", expressionName, Wrapped(saveLook)));
        if (canBlink)
        {
            var blink = new Button { Content = "Blink at the playhead" };
            blink.Click += (_, _) => status.Text = canvas.AddBlinks((int)(blinkTicks.Value ?? 2), (int)(blinkEvery.Value ?? 0));
            more.Children.Add(Section("Blink", "The eyes close for a few ticks, then reopen. Repeat above 0 keeps blinking to the end.",
                Wrapped(Labelled("Closed for (ticks)", blinkTicks), Labelled("Repeat every (ticks, 0 = once)", blinkEvery)), Wrapped(blink)));
        }
        if (canTalk)
        {
            var talk = new Button { Content = "Talk at the playhead" };
            talk.Click += (_, _) => status.Text = canvas.Talk((int)(talkLength.Value ?? 16), (int)(talkBeat.Value ?? 2));
            more.Children.Add(Section("Talk", "The mouth flaps between its open shapes and its resting shape.",
                Wrapped(Labelled("For (ticks)", talkLength), Labelled("Beat (ticks)", talkBeat)), Wrapped(talk)));
        }

        var rows = new List<Control>();
        foreach (var feature in features)
        {
            var box = new ComboBox { ItemsSource = feature.Drawings, MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Stretch };
            box.SelectedIndex = Math.Clamp(switchChoice.GetValueOrDefault(feature.Feature, 0), 0, Math.Max(0, feature.Drawings.Length - 1));
            var name = feature.Feature;
            box.SelectionChanged += (_, _) => switchChoice[name] = box.SelectedIndex;
            var go = new Button { Content = "Switch here" };
            go.Click += (_, _) => { if (box.SelectedItem is string drawing) status.Text = canvas.SwitchFeature(name, drawing, (int)(holdTicks.Value ?? 0)); };
            rows.Add(new TextBlock { Text = FaceParts.Plural(feature.Feature), FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#C9CFDD") });
            rows.Add(box);
            rows.Add(Wrapped(go));
        }
        more.Children.Add(Section("Switch a drawing", "Pick a drawing and switch the feature to it at the playhead. Use Return after to make it a quick change.", rows.ToArray()));
        animateHost.Children.Add(new Expander { Header = "More controls", Content = more, IsExpanded = false });
    }

    /// <summary>A small picture of a head shape with a simple face, so its character shows before it is added.</summary>
    /// <summary>A small picture of a head for a view: its outline and shading, with the eyes and mouth where that view puts them.</summary>
    private static Control HeadTile(HeadShape shape, string view)
    {
        const double Box = 52, NeckRoom = 12;
        var height = Box;
        var width = Box / shape.Aspect;
        if (width > Box) { width = Box; height = Box * shape.Aspect; }
        var scaleX = width / 100;
        var scaleY = height / 100;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var points = Inklapse.Core.Tools.BezierShapes.Flatten(shape.Nodes, true);
            g.BeginFigure(new Point(points[0].X * scaleX, points[0].Y * scaleY), true);
            foreach (var p in points.Skip(1)) g.LineTo(new Point(p.X * scaleX, p.Y * scaleY));
            g.EndFigure(true);
        }
        var canvasBox = new Canvas { Width = width, Height = height + NeckRoom };
        // The neck first, so the head sits over it: straight down for a front view, leaning toward the back of the head when turned.
        var neckLean = FaceViews.IsSide(view) ? 0.14 : FaceViews.IsThreeQuarter(view) ? 0.05 : 0;
        double Lean(double f) => FaceViews.FacesRight(view) ? 1 - (f + neckLean) : f + neckLean;
        var neck = new Avalonia.Controls.Shapes.Polygon
        {
            Points = new Avalonia.Collections.AvaloniaList<Point>
            {
                new(width * Lean(0.36), height * 0.8), new(width * Lean(0.64), height * 0.8), new(width * Lean(0.62), height + 3), new(width * Lean(0.8), height + NeckRoom),
                new(width * Lean(0.2), height + NeckRoom), new(width * Lean(0.38), height + 3)
            },
            Fill = Brush.Parse(shape.Fill), Stroke = Brush.Parse("#27304A"), StrokeThickness = 2, StrokeJoin = PenLineJoin.Round
        };
        canvasBox.Children.Add(neck);
        canvasBox.Children.Add(new Avalonia.Controls.Shapes.Path { Data = geometry, Fill = Brush.Parse(shape.Fill), Stroke = Brush.Parse("#27304A"), StrokeThickness = 2, StrokeJoin = PenLineJoin.Round });
        foreach (var layer in shape.Shading ?? Array.Empty<ShapeLayer>())
        {
            var shade = Inklapse.Core.Tools.BezierShapes.Flatten(layer.Nodes, true);
            if (shade.Count < 3 || layer.Fill == null) continue;
            var shadeGeometry = new StreamGeometry();
            using (var g = shadeGeometry.Open())
            {
                g.BeginFigure(new Point(shade[0].X * scaleX, shade[0].Y * scaleY), true);
                foreach (var p in shade.Skip(1)) g.LineTo(new Point(p.X * scaleX, p.Y * scaleY));
                g.EndFigure(true);
            }
            canvasBox.Children.Add(new Avalonia.Controls.Shapes.Path { Data = shadeGeometry, Fill = new SolidColorBrush(Color.Parse(layer.Fill), layer.Opacity) });
        }
        // Eyes as (position across the head, size), and the mouth as (centre, width), for a head facing left; a head facing right is the mirror image.
        var right = FaceViews.FacesRight(view);
        double Across(double f) => right ? 1 - f : f;
        var eyes = FaceViews.IsSide(view) ? new[] { (0.24, 0.8) } : FaceViews.IsThreeQuarter(view) ? new[] { (0.22, 1.0), (0.6, 0.72) } : new[] { (0.3, 1.0), (0.7, 1.0) };
        var (mouthAt, mouthWidth) = FaceViews.IsSide(view) ? (0.16, 0.1) : FaceViews.IsThreeQuarter(view) ? (0.4, 0.2) : (0.5, 0.24);
        foreach (var (x, size) in eyes)
        {
            var eye = new Avalonia.Controls.Shapes.Ellipse { Width = width * 0.1 * size, Height = width * 0.13, Fill = Brush.Parse("#27304A") };
            Canvas.SetLeft(eye, width * Across(x) - eye.Width / 2);
            Canvas.SetTop(eye, height * (FaceViews.IsSide(view) ? 0.4 : 0.42));
            canvasBox.Children.Add(eye);
        }
        var mouthY = FaceViews.IsSide(view) ? 0.69 : 0.7;
        var smile = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse($"M {width * Across(mouthAt - mouthWidth / 2):0.#},{height * mouthY:0.#} Q {width * Across(mouthAt):0.#},{height * (mouthY + 0.1):0.#} {width * Across(mouthAt + mouthWidth / 2):0.#},{height * mouthY:0.#}"),
            Stroke = Brush.Parse("#27304A"), StrokeThickness = 1.6, StrokeLineCap = PenLineCap.Round
        };
        canvasBox.Children.Add(smile);
        return new Border { Child = canvasBox, Width = Box + 16, Height = Box + NeckRoom + 6, Background = Brush.Parse("#F2EFE9"), CornerRadius = new CornerRadius(5), Padding = new Thickness(4, 2) };
    }

    /// <summary>A small picture of one drawing, on a light card so dark lines show.</summary>
    private static Control FaceTile(FaceSet set, int index)
    {
        var variant = set.Variants[index];
        const double Width = 52, Height = 34;
        var scale = Math.Min((Width - 6) / set.Width, (Height - 4) / set.Height);
        var offsetX = (Width - set.Width * scale) / 2;
        var offsetY = (Height - set.Height * scale) / 2;
        var points = Inklapse.Core.Tools.BezierShapes.Flatten(variant.Nodes, variant.Closed);
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(offsetX + points[0].X * scale, offsetY + points[0].Y * scale), variant.Fill != null);
            foreach (var p in points.Skip(1)) g.LineTo(new Point(offsetX + p.X * scale, offsetY + p.Y * scale));
            g.EndFigure(variant.Closed);
        }
        var card = new Grid { Width = Width, Height = Height };
        card.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = geometry, Width = Width, Height = Height,
            Fill = variant.Fill == null ? null : Brush.Parse(variant.Fill),
            Stroke = variant.Stroke == null ? null : Brush.Parse(variant.Stroke),
            StrokeThickness = Math.Max(1, variant.StrokeWidth * scale), StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round
        });
        foreach (var layer in variant.Layers ?? Array.Empty<ShapeLayer>())
        {
            var layerPoints = Inklapse.Core.Tools.BezierShapes.Flatten(layer.Nodes, layer.Closed);
            if (layerPoints.Count < 2) continue;
            var layerGeometry = new StreamGeometry();
            using (var g = layerGeometry.Open())
            {
                g.BeginFigure(new Point(offsetX + layerPoints[0].X * scale, offsetY + layerPoints[0].Y * scale), layer.Fill != null);
                foreach (var p in layerPoints.Skip(1)) g.LineTo(new Point(offsetX + p.X * scale, offsetY + p.Y * scale));
                g.EndFigure(layer.Closed);
            }
            card.Children.Add(new Avalonia.Controls.Shapes.Path
            {
                Data = layerGeometry, Width = Width, Height = Height, Opacity = layer.Opacity,
                Fill = layer.Fill == null ? null : Brush.Parse(layer.Fill),
                Stroke = layer.Stroke == null ? null : Brush.Parse(layer.Stroke),
                StrokeThickness = Math.Max(0.6, layer.StrokeWidth * scale), StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round
            });
        }
        return new Border { Child = card, Background = Brush.Parse("#F2EFE9"), CornerRadius = new CornerRadius(5), Width = Width, Height = Height };
    }

    /// <summary>Controls that flow onto more lines when the panel is narrow.</summary>
    private static WrapPanel Wrapped(params Control[] children)
    {
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 8 };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    private static StackPanel Row(params Control[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    private static StackPanel Labelled(string text, Control control)
    {
        // Controls that live across rebuilds of a section leave their old row first.
        if (control.Parent is Panel old) old.Children.Remove(control);
        return LabelledRow(text, control);
    }

    private static StackPanel LabelledRow(string text, Control control) => Row(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8") }, control);

    private static StackPanel Section(string heading, string help, params Control[] content)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = heading, FontSize = 16, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(new TextBlock { Text = help, FontSize = 13, Foreground = Brush.Parse("#A8AFBF"), TextWrapping = TextWrapping.Wrap });
        foreach (var child in content) panel.Children.Add(child);
        return panel;
    }

    private Character? Current => characters.SelectedIndex >= 0 && characters.SelectedIndex < library.Length ? library[characters.SelectedIndex] : null;

    private void Refill(string? select)
    {
        characters.ItemsSource = library.Select(c => $"{c.Name}   ·   {c.Parts.Length} parts, {c.Clips.Length} clips").ToList();
        characters.SelectedIndex = select == null ? (library.Length > 0 ? 0 : -1) : Array.FindIndex(library, c => c.Name == select);
        ShowCharacter();
    }

    private void ShowCharacter()
    {
        var character = Current;
        title.Text = character?.Name ?? "No character selected";
        detail.Text = character == null ? "Save the parts you have rigged as a character to reuse them in any animation." :
            $"{character.Parts.Length} parts: {string.Join(", ", character.Parts.Take(12).Select(p => p.Name))}{(character.Parts.Length > 12 ? ", …" : "")}";
        clips.ItemsSource = character?.Clips.Select(c => $"{c.Name}   ·   {c.Length:0.#} ticks").ToList();
        if (character?.Clips.Length > 0) clips.SelectedIndex = 0;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        var character = Current;
        place.IsEnabled = deleteCharacter.IsEnabled = character != null;
        apply.IsEnabled = character != null && clips.SelectedIndex >= 0 && canvas.HasRigSelection;
        deleteClip.IsEnabled = character != null && clips.SelectedIndex >= 0;
        saveCharacter.IsEnabled = canvas.HasRigSelection;
        saveClip.IsEnabled = savePose.IsEnabled = character != null && canvas.HasRigSelection;
    }

    private void Persist()
    {
        try { CharacterLibrary.Save(LibraryPath, library); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "Could not save the library: " + ex.Message; }
    }

    private void SaveCharacter()
    {
        var name = characterName.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { status.Text = "Give the character a name first."; return; }
        if (CharacterFromSelection(name) is not { } character) { status.Text = "Select the parts of the character on the canvas first."; return; }
        library = CharacterLibrary.Upsert(library, character);
        Persist();
        Refill(character.Name);
        characterName.Text = "";
        status.Text = $"Saved {character.Name}: {character.Parts.Length} parts" + (character.Clips.Length > 0 ? " and its animation as a clip." : ".");
    }

    private Character? CharacterFromSelection(string name)
    {
        var character = canvas.CharacterFromSelection(name);
        return character != null && CharacterRules.IsValid(character) ? character : null;
    }

    private void SaveClip()
    {
        if (Current is not { } character) return;
        var name = clipName.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { status.Text = "Give the clip a name first."; return; }
        if (canvas.ClipFromSelection(name) is not { } clip) { status.Text = "Nothing is animated in the selection. Turn on Auto-key and animate the parts first."; return; }
        var known = character.Parts.Select(p => p.Name).ToHashSet();
        var matched = clip.Parts.Where(pair => known.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        if (matched.Count == 0) { status.Text = $"None of the animated parts match {character.Name}'s parts by name."; return; }
        var updated = character with { Clips = character.Clips.Where(c => !string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)).Append(clip with { Parts = matched }).ToArray() };
        if (!CharacterRules.IsValid(updated)) { status.Text = "That clip could not be saved."; return; }
        library = CharacterLibrary.Upsert(library, updated);
        Persist();
        Refill(character.Name);
        clipName.Text = "";
        status.Text = $"Saved clip {name} ({clip.Length:0.#} ticks, {matched.Count} parts).";
    }

    private async Task Import()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
        var files = await storage.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Import characters",
            AllowMultiple = false,
            FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("Character library") { Patterns = new[] { "*.json" } } }
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        var incoming = CharacterLibrary.Load(path);
        if (incoming.Length == 0) { status.Text = "That file has no valid characters in it."; return; }
        foreach (var character in incoming) library = CharacterLibrary.Upsert(library, character);
        Persist();
        Refill(incoming[0].Name);
        status.Text = $"Imported {incoming.Length} characters: {string.Join(", ", incoming.Select(c => c.Name))}.";
    }

    private void SavePose()
    {
        if (Current is not { } character) return;
        var name = clipName.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { status.Text = "Give the pose a name first."; return; }
        if (canvas.PoseFromSelection(name) is not { } pose) { status.Text = "The selected parts are at rest, so there is no pose to save. Pose them first."; return; }
        var known = character.Parts.Select(p => p.Name).ToHashSet();
        var matched = pose.Parts.Where(pair => known.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        if (matched.Count == 0) { status.Text = $"None of the posed parts match {character.Name}'s parts by name."; return; }
        var updated = character with { Clips = character.Clips.Where(c => !string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)).Append(pose with { Parts = matched }).ToArray() };
        if (!CharacterRules.IsValid(updated)) { status.Text = "That pose could not be saved."; return; }
        library = CharacterLibrary.Upsert(library, updated);
        Persist();
        Refill(character.Name);
        clipName.Text = "";
        status.Text = $"Saved pose {name} ({matched.Count} parts). Apply it like a clip.";
    }

    private void Place()
    {
        if (Current is not { } character) return;
        canvas.PlaceCharacter(character);
        status.Text = $"Placed {character.Name} on the current layer.";
        RefreshButtons();
    }

    private void ApplyClip()
    {
        if (Current is not { } character || clips.SelectedIndex < 0) return;
        var clip = character.Clips[clips.SelectedIndex];
        var moved = canvas.ApplyClipToSelection(clip, (double)(speed.Value ?? 1), (int)(repeats.Value ?? 1), reversed.IsChecked == true);
        status.Text = moved == 0 ? "No selected part matches that clip's parts by name." :
            $"Applied {clip.Name} to {moved} parts from tick {canvas.CurrentTick} for {ClipOps.Duration(clip, (double)(speed.Value ?? 1), (int)(repeats.Value ?? 1)):0.#} ticks.";
    }

    private void DeleteClip()
    {
        if (Current is not { } character || clips.SelectedIndex < 0) return;
        var removed = character.Clips[clips.SelectedIndex];
        library = CharacterLibrary.Upsert(library, character with { Clips = character.Clips.Where(c => c != removed).ToArray() });
        Persist();
        Refill(character.Name);
        status.Text = $"Deleted clip {removed.Name}.";
    }

    private void DeleteCharacter()
    {
        if (Current is not { } character) return;
        library = CharacterLibrary.Remove(library, character.Name);
        Persist();
        Refill(null);
        status.Text = $"Deleted {character.Name}.";
    }
}
