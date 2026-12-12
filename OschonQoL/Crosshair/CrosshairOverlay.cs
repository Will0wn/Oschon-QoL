using System;
using System.IO;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace OschonQoL.Crosshair;

/// <summary>Draws the crosshair, brighter when a target is under it, and feeds the targeting.</summary>
public sealed class CrosshairOverlay : IDisposable
{
    private const string BaseFile = "crosshair-forever.tga";
    private const string HitFile = "crosshair-forever-hit.tga";

    private readonly Configuration configuration;
    private readonly CrosshairMode mode;
    private readonly CrosshairAim aim;
    private readonly CrosshairTargeting targeting;
    private readonly IDalamudTextureWrap baseTexture;
    private readonly IDalamudTextureWrap hitTexture;

    public CrosshairOverlay(
        Configuration configuration,
        CrosshairMode mode,
        CrosshairAim aim,
        CrosshairTargeting targeting,
        ITextureProvider textures,
        string mediaDirectory)
    {
        this.configuration = configuration;
        this.mode = mode;
        this.aim = aim;
        this.targeting = targeting;
        this.baseTexture = LoadTexture(textures, Path.Combine(mediaDirectory, BaseFile));
        this.hitTexture = LoadTexture(textures, Path.Combine(mediaDirectory, HitFile));
    }

    public void Draw()
    {
        if (!this.mode.Engaged)
        {
            this.targeting.Idle();
            return;
        }

        var point = this.aim.ScreenPoint();
        var under = this.aim.Find(point, enemiesOnly: false);
        this.targeting.Update(point, under);

        var half = new Vector2(this.configuration.CrosshairSize / 2f);
        var texture = under is null ? this.baseTexture : this.hitTexture;
        uint color = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, this.configuration.CrosshairOpacity));
        ImGui.GetBackgroundDrawList().AddImage(texture.Handle, point - half, point + half, Vector2.Zero, Vector2.One, color);
    }

    public void Dispose()
    {
        this.baseTexture.Dispose();
        this.hitTexture.Dispose();
    }

    private static IDalamudTextureWrap LoadTexture(ITextureProvider textures, string path)
    {
        var image = TgaImage.Load(path);
        return textures.CreateFromRaw(RawImageSpecification.Bgra32(image.Width, image.Height), image.Pixels, Path.GetFileName(path));
    }
}
