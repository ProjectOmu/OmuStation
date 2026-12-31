// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Omu.Server.Skills;
using Content.Shared.Administration;
using Content.Shared.Players;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Server.Administration.Commands
{
    [AdminCommand(AdminFlags.Debug)]
    public sealed class SetSkillCommand : LocalizedEntityCommands
    {
        [Dependency] private readonly IPlayerManager _playerManager = default!;
        [Dependency] private readonly SkillSystem _skillSystem = default!;

        public override string Command => "setskill";

        public override string Description => Loc.GetString("cmd-setskill-desc");

        public override void Execute(IConsoleShell shell, string argStr, string[] args)
        {
            if (args.Length < 3)
            {
                shell.WriteLine(Loc.GetString("shell-wrong-arguments-number"));
                return;
            }

            if (!int.TryParse(args[2], out var skillLevel))
            {
                shell.WriteLine(Loc.GetString("shell-entity-uid-must-be-number"));
                return;
            }

            if (!_playerManager.TryGetSessionByUsername(args[0], out var session))
            {
                shell.WriteLine(Loc.GetString("shell-target-player-does-not-exist"));
                return;
            }
            var playerMind = session.GetMind();
            if (playerMind == null) return;
            if (args.Length > 3)
            {
                if (bool.TryParse(args[3], out var result))
                {
                    if (result)
                    {
                        _skillSystem.EnsureSetSkill((EntityUid) playerMind, args[1], skillLevel, onlyIncrease: false);
                        return;
                    }
                }
            }
            _skillSystem.TrySetSkill((EntityUid) playerMind, args[1], skillLevel, onlyIncrease: false);
        }

        public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
        {
            if (args.Length == 0)
                return CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Help);

            return CompletionResult.Empty;
        }
    }
}