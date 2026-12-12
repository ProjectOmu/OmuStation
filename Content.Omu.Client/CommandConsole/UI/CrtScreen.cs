// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class CrtScreen : Control
{
    private static readonly ProtoId<ShaderPrototype> TubeShader = "CrtScreen";

    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    private readonly ShaderInstance _shader;
    private IRenderTexture? _picture;

    public CrtScreen()
    {
        IoCManager.InjectDependencies(this);

        _shader = _prototype.Index(TubeShader).InstanceUnique();
        RectClipContent = true;
    }

    public bool Powered { get; set; } = true;

    public float Warp { get; set; }

    public float Wobble { get; set; }

    public float Seed { get; set; }

    protected override void Draw(IRenderHandle handle)
    {
        base.Draw(handle);

        var size = (Vector2i) PixelSize;
        if (size.X <= 0 || size.Y <= 0)
            return;

        if (_picture == null || _picture.Size != size)
        {
            _picture?.Dispose();
            _picture = _clyde.CreateRenderTarget(size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8),
                new TextureSampleParameters { Filter = true },
                nameof(CrtScreen));
        }

        var screen = handle.DrawingHandleScreen;
        handle.RenderInRenderTarget(_picture,
            () =>
            {
                if (!Powered)
                    return;

                screen.SetTransform(Matrix3x2.Identity);
                handle.SetScissor(null);
                foreach (var child in Children)
                {
                    _ui.RenderControl(handle, child, (Vector2i) child.PixelPosition);
                }
            },
            Color.Black.WithAlpha(0f));

        _shader.SetParameter("warp", Powered ? Warp : 0f);
        _shader.SetParameter("wobble", Powered ? Wobble : 0f);
        _shader.SetParameter("seed", Seed);
        screen.UseShader(_shader);
        screen.DrawTextureRect(_picture.Texture, PixelSizeBox);
        screen.UseShader(null);
    }

    protected override void RenderChildOverride(ref ControlRenderArguments args, int childIndex, Vector2i position)
    {
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        _picture?.Dispose();
        _picture = null;
    }
}
