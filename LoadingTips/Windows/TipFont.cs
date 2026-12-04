using System;
using Dalamud;
using Dalamud.Interface.ManagedFontAtlas;

namespace LoadingTips.Windows;

/// <summary>
/// The user's Dalamud UI font, with the Latin Extended-A letters it may lack filled in from Noto Sans.
/// The game's own fonts (used when Dalamud is set to the game font) have no ő, ű, Ő or Ű, so Hungarian
/// text showed "=" in their place. Glyphs the main font already has are kept; only missing ones are added.
/// </summary>
public sealed class TipFont : IDisposable
{
    // Latin-1 Supplement and Latin Extended-A: á é í ó ö ú ü plus ő ű and the rest of Central European letters.
    private static readonly ushort[] ExtraGlyphs = [0x00A0, 0x00FF, 0x0100, 0x017F, 0];

    public TipFont()
    {
        var uiBuilder = Plugin.PluginInterface.UiBuilder;
        Handle = uiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var spec = uiBuilder.DefaultFontSpec;
            var font = spec.AddToBuildToolkit(tk);
            tk.AddDalamudAssetFont(DalamudAsset.NotoSansCjkMedium, new SafeFontConfig
            {
                SizePx = spec.SizePx,
                GlyphRanges = ExtraGlyphs,
                MergeFont = font,
            });
            tk.Font = font;
        }));
    }

    public IFontHandle Handle { get; }

    /// <summary>Use the font until the returned value is disposed. Before the font is built, the default font is used.</summary>
    public IDisposable Push() => Handle.Push();

    public void Dispose() => Handle.Dispose();
}
