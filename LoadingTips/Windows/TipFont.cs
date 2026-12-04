using System;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;

namespace LoadingTips.Windows;

/// <summary>
/// Fonts for tip text. Dalamud's default UI font is the game's AXIS font, which has no ő, ű, Ő or Ű,
/// so Hungarian text showed the fallback mark ("〓", looks like "=") in their place. Noto Sans CJK, the
/// other font Dalamud ships, lacks them too; Inconsolata is the only bundled font that has them.
/// <para>
/// <see cref="Main"/> is the user's UI font with the Latin letters it lacks merged in from Inconsolata
/// (letters the UI font has are kept). As a safety net, <see cref="PushFor"/> checks the text against the
/// font actually built and switches to <see cref="Fallback"/> whenever a character would still show the
/// fallback mark.
/// </para>
/// </summary>
public sealed class TipFont : IDisposable
{
    private static readonly ushort[] LatinExtras = [0x00A0, 0x00FF, 0x0100, 0x017F, 0];
    private static readonly ushort[] FallbackRanges = [0x0020, 0x007E, 0x00A0, 0x00FF, 0x0100, 0x017F, 0x2000, 0x206F, 0x3013, 0x3013, 0];

    public TipFont()
    {
        var uiBuilder = Plugin.PluginInterface.UiBuilder;
        Main = uiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var spec = uiBuilder.DefaultFontSpec;
            var font = spec.AddToBuildToolkit(tk);
            tk.AddDalamudAssetFont(DalamudAsset.InconsolataRegular, new SafeFontConfig
            {
                SizePx = spec.SizePx,
                GlyphRanges = LatinExtras,
                MergeFont = font,
            });
            tk.Font = font;
        }));
        Fallback = uiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var size = uiBuilder.DefaultFontSpec.SizePx;
            var font = tk.AddDalamudAssetFont(DalamudAsset.NotoSansCjkMedium, new SafeFontConfig
            {
                SizePx = size,
                GlyphRanges = FallbackRanges,
            });
            tk.AddDalamudAssetFont(DalamudAsset.InconsolataRegular, new SafeFontConfig
            {
                SizePx = size,
                GlyphRanges = LatinExtras,
                MergeFont = font,
            });
            tk.Font = font;
        }));
    }

    public IFontHandle Main { get; }
    public IFontHandle Fallback { get; }

    /// <summary>Which font the last <see cref="PushFor"/> chose, for the Debug tab.</summary>
    public string LastChoice { get; private set; } = "none yet";

    /// <summary>The main font, for UI text that isn't tip text.</summary>
    public IDisposable Push() => Main.Push();

    /// <summary>The main font if it can draw every character of the text, otherwise the Noto Sans fallback.</summary>
    public IDisposable PushFor(string? text)
    {
        if (string.IsNullOrEmpty(text) || !Fallback.Available)
            return Main.Push();
        var main = Main.Push();
        var missing = FirstMissing(text);
        if (missing == null)
        {
            LastChoice = "main font";
            return main;
        }
        main.Dispose();
        LastChoice = $"fallback (main font has no '{missing}')";
        return Fallback.Push();
    }

    /// <summary>Whether the font currently pushed has a real glyph for the character (not the fallback mark).</summary>
    public static unsafe bool HasGlyph(char c) => ImGui.GetFont().FindGlyphNoFallback(c) != null;

    /// <summary>A description of the main font for the Debug tab: build state and whether ő/ű are real glyphs.</summary>
    public string Describe()
    {
        if (Main.LoadException is { } error)
            return $"main font failed to build: {error.Message}";
        if (!Main.Available)
            return "main font not built yet";
        using (Main.Push())
            return $"main font has ő: {(HasGlyph('ő') ? "yes" : "no")}, ű: {(HasGlyph('ű') ? "yes" : "no")}, fallback mark: U+{(int)ImGui.GetFont().FallbackChar:X4}";
    }

    private static char? FirstMissing(string text)
    {
        foreach (var c in text)
        {
            if (c >= 0x20 && !HasGlyph(c))
                return c;
        }
        return null;
    }

    public void Dispose()
    {
        Main.Dispose();
        Fallback.Dispose();
    }
}
