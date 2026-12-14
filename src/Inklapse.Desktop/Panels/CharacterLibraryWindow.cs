using Avalonia.Platform.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Inklapse.Core.Animation;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The character library: rigs saved from the parts you select (with their parent links, joints and animation), kept between animations. Drop a
/// character into any scene, and lay its saved clips (walk, wave, ...) onto it at the playhead, at any speed, direction and repeat count.
/// </summary>
public sealed class CharacterLibraryWindow : Window
{
    private static CharacterLibraryWindow? open;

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

    private CharacterLibraryWindow(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        Title = "Characters";
        Width = 820;
        Height = 560;
        MinWidth = 640;
        MinHeight = 420;
        Background = Brush.Parse("#1B1E25");
        FontSize = 15;

        var newCharacter = Section("New character", "Select the parts of a rig on the canvas (a group selects all its parts), name it and save. Parent links, pivots and any animation come with it.",
            Row(characterName, saveCharacter));
        var left = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
        var heading = new TextBlock { Text = "Library", FontSize = 20, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(heading, Avalonia.Controls.Dock.Top);
        left.Children.Add(heading);
        import.Margin = new Thickness(0, 0, 0, 10);
        ToolTip.SetTip(import, "Add the characters from another library file (such as the cats in the samples folder)");
        DockPanel.SetDock(import, Avalonia.Controls.Dock.Bottom);
        left.Children.Add(import);
        DockPanel.SetDock(newCharacter, Avalonia.Controls.Dock.Bottom);
        left.Children.Add(newCharacter);
        characters.Margin = new Thickness(0, 0, 0, 12);
        left.Children.Add(characters);

        var right = new StackPanel { Spacing = 12, Margin = new Thickness(16) };
        right.Children.Add(title);
        right.Children.Add(detail);
        right.Children.Add(Row(place, deleteCharacter));
        right.Children.Add(Section("Clips", "Each clip is a saved animation of this character. Select the character on the canvas, put the playhead where it should start, and apply a clip.",
            clips, Row(Labelled("Speed", speed), Labelled("Repeat", repeats), reversed), Row(apply, deleteClip)));
        right.Children.Add(Section("New clip", "Animate the selected parts with Auto-key, then save that stretch of animation to the character chosen on the left. Parts are matched by name.",
            Row(clipName, saveClip), Row(savePose)));
        right.Children.Add(status);

        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("280,*") };
        split.Children.Add(left);
        var scroll = new ScrollViewer { Content = right };
        Grid.SetColumn(scroll, 1);
        split.Children.Add(scroll);
        Content = split;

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
        Closed += (_, _) => open = null;
        Activated += (_, _) => RefreshButtons();
        Refill(null);
    }

    public static void ShowOrActivate(Window owner, DrawingCanvas canvas)
    {
        if (open != null) { open.Activate(); return; }
        open = new CharacterLibraryWindow(canvas);
        open.Show(owner);
    }

    private static StackPanel Row(params Control[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    private static StackPanel Labelled(string text, Control control) => Row(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8") }, control);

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
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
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
