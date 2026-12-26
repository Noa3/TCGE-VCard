// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    public override void _EnterTree() => DeviceUi.TableShown(true);

    public override void _ExitTree()
    {
        DeviceUi.TableShown(false);
        ReleaseAttentionAudio();
        ReleaseManaActionAssets();
        if (_menu is not null) _menu.SpiritModelsChanged -= OnSpiritModelsChanged;
        ReleaseSpiritFigures();
        if (_stackTargets is not null) _stackTargets.TargetChosen -= ChooseStackTarget;
        _stackTargets = null;
        if (_preview is not null) _preview.SurfaceChanged -= UpdatePreviewArtworkNotice;
        // A disposed Node wrapper may still be retained by a caller. Its PackedScene must not
        // keep card-shell textures alive until Mono unloads after the rendering shutdown begins.
        _actorScene?.Dispose();
        _actorScene=null!;
    }
}
