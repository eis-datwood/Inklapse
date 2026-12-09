namespace Inklapse.Core.Tests;

public sealed class ShortcutTests
{
    private static ShortcutGesture G(string text)
    {
        Assert.True(ShortcutGesture.TryParse(text, out var gesture));
        return gesture;
    }

    [Theory]
    [InlineData("F7", "F7")]
    [InlineData("shift+ctrl+z", "Ctrl+Shift+Z")]
    [InlineData("Alt+Enter", "Alt+Enter")]
    [InlineData("Control+OemComma", "Ctrl+OemComma")]
    public void Gestures_parse_to_canonical_text(string text, string expected) => Assert.Equal(expected, G(text).ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Ctrl+Z")]
    [InlineData("Bogus+Z")]
    [InlineData("Ctrl+Z!")]
    [InlineData("1")]
    public void Bad_gestures_are_rejected(string? text) => Assert.False(ShortcutGesture.TryParse(text, out _));

    [Theory]
    [InlineData("Escape", false)]
    [InlineData("LeftShift", false)]
    [InlineData("Ctrl+LeftCtrl", false)]
    [InlineData("F7", true)]
    public void Reserved_and_modifier_keys_cannot_be_assigned(string text, bool assignable) => Assert.Equal(assignable, G(text).IsAssignable);

    [Fact]
    public void Only_command_modifiers_count_as_not_typing()
    {
        Assert.False(G("Shift+A").HasCommandModifier);
        Assert.True(G("Ctrl+A").HasCommandModifier);
        Assert.True(G("Alt+A").HasCommandModifier);
    }

    [Fact]
    public void Every_default_shortcut_is_valid_and_unique()
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var action in ShortcutCatalog.All.Where(action => action.Default != ""))
        {
            Assert.True(ShortcutGesture.TryParse(action.Default, out var gesture), action.Id);
            Assert.True(gesture.IsAssignable, action.Id);
            Assert.True(used.Add(gesture.ToString()), $"{action.Id} repeats {gesture}");
        }
    }

    [Fact]
    public void Action_ids_are_unique()
    {
        Assert.Equal(ShortcutCatalog.All.Count, ShortcutCatalog.All.Select(action => action.Id).Distinct().Count());
    }

    [Fact]
    public void Insert_frame_defaults_to_F7()
    {
        Assert.Equal("F7", new ShortcutMap().GestureOf(ShortcutCatalog.InsertFrame));
    }

    [Fact]
    public void Every_toolbox_slot_has_a_shortcut_action()
    {
        foreach (var slot in ToolCatalog.Slots) Assert.NotNull(ShortcutCatalog.Find(ShortcutCatalog.ToolId(slot)));
    }

    [Fact]
    public void Assigning_a_taken_gesture_takes_it_from_the_other_action()
    {
        var overrides = ShortcutMap.Assign(null, ShortcutCatalog.InsertFrame, G("Ctrl+N"), out var displaced);
        Assert.Equal("file.new", displaced);
        var map = new ShortcutMap(overrides);
        Assert.Equal("Ctrl+N", map.GestureOf(ShortcutCatalog.InsertFrame));
        Assert.Equal("", map.GestureOf("file.new"));
        Assert.Equal(ShortcutCatalog.InsertFrame, map.OwnerOf(G("Ctrl+N")));
    }

    [Fact]
    public void Assigning_an_actions_own_gesture_changes_nothing()
    {
        var overrides = ShortcutMap.Assign(null, ShortcutCatalog.InsertFrame, G("F7"), out var displaced);
        Assert.Null(displaced);
        Assert.Empty(overrides);
    }

    [Fact]
    public void Unbinding_and_resetting_work()
    {
        var unbound = ShortcutMap.Unbind(null, "file.save");
        Assert.Equal("", new ShortcutMap(unbound).GestureOf("file.save"));
        var reset = ShortcutMap.Reset(unbound, "file.save");
        Assert.Equal("Ctrl+S", new ShortcutMap(reset).GestureOf("file.save"));
    }

    [Fact]
    public void Damaged_or_reserved_overrides_fall_back_to_the_default()
    {
        var map = new ShortcutMap(new Dictionary<string, string> { ["file.save"] = "nonsense!!", ["file.open"] = "Escape", ["no.such.action"] = "F1" });
        Assert.Equal("Ctrl+S", map.GestureOf("file.save"));
        Assert.Equal("Ctrl+O", map.GestureOf("file.open"));
        Assert.Equal("", map.GestureOf("no.such.action"));
    }

    [Fact]
    public void Shortcut_overrides_survive_a_settings_round_trip()
    {
        var path = Path.Combine(Path.GetTempPath(), "inklapse-shortcuts-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var settings = new AppSettings { Shortcuts = new Dictionary<string, string> { [ShortcutCatalog.InsertFrame] = "Ctrl+F7" } };
            SettingsStorage.Save(path, settings);
            Assert.Equal("Ctrl+F7", new ShortcutMap(SettingsStorage.Load(path).Shortcuts).GestureOf(ShortcutCatalog.InsertFrame));
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }
}
