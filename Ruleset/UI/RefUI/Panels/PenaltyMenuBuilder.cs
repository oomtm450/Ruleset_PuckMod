using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using System.Collections.Generic;
using System.Linq;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>
    /// Builds the menu shown when a player is clicked (Builder):
    ///   #12 Name
    ///   Give penalty ▸ [penalty types] ▸ [victims from the other team, or "No victim"]
    ///   (goalie interference targets the other team's goaltender directly)
    ///   Remove Red's shortest penalty
    ///   Remove all penalties ▸ Yes, remove all
    /// Penalties that have no victim are sent directly from the second level.
    /// </summary>
    public sealed class PenaltyMenuBuilder {
        private const string NoVictimArg = PenaltyDefinition.NoVictim;

        private readonly ICommandSender _commands;

        public PenaltyMenuBuilder(ICommandSender commands) {
            _commands = commands;
        }

        public IReadOnlyList<MenuItem> Build(PlayerInfo penalized, IReadOnlyList<PlayerInfo> possibleVictims) {
            return new List<MenuItem> {
                MenuItem.Header(penalized.DisplayName),
                MenuItem.Submenu("Give penalty", BuildPenaltyItems(penalized, possibleVictims)),
                MenuItem.Separator(),
                // /removepen targets the team, not this player: Ruleset removes the team's
                // penalty with the least time left, so the label says exactly that.
                MenuItem.Item($"Remove {penalized.Team.DisplayName()}'s shortest penalty",
                    () => _commands.Send(RefCommands.RemovePenalty(penalized.Team))),
                // Both teams; the submenu is the confirm step, so it can't be clicked by accident.
                MenuItem.Submenu("Remove all penalties", new List<MenuItem> {
                    MenuItem.Header("Both teams"),
                    MenuItem.Item("Yes, remove all", () => _commands.Send(RefCommands.RemoveAllPenalties())),
                }),
            };
        }

        private List<MenuItem> BuildPenaltyItems(PlayerInfo penalized, IReadOnlyList<PlayerInfo> possibleVictims) {
            return PenaltyDefinitions.All.Select(penalty => BuildPenaltyItem(penalty, penalized, possibleVictims)).ToList();
        }

        private MenuItem BuildPenaltyItem(PenaltyDefinition penalty, PlayerInfo penalized, IReadOnlyList<PlayerInfo> possibleVictims) {
            switch (penalty.Victim) {
                case VictimKind.ChosenPlayer:
                    return MenuItem.Submenu(penalty.DisplayName, BuildVictimItems(penalty, penalized, possibleVictims));

                case VictimKind.OpposingGoalie:
                    // The victim is always the other team's goaltender, so no submenu.
                    PlayerInfo goalie = possibleVictims.FirstOrDefault(p => p.IsGoalie);
                    string label = goalie != null ? $"{penalty.DisplayName} (on {goalie.DisplayName})"
                                                  : $"{penalty.DisplayName} (no goalie found)";
                    return MenuItem.Item(label, () => Give(penalty, penalized, goalie?.SteamId ?? NoVictimArg));

                default:
                    return MenuItem.Item(penalty.DisplayName, () => Give(penalty, penalized, NoVictimArg));
            }
        }

        private List<MenuItem> BuildVictimItems(PenaltyDefinition penalty, PlayerInfo penalized, IReadOnlyList<PlayerInfo> possibleVictims) {
            var items = new List<MenuItem> { MenuItem.Header("Victim") };
            items.AddRange(possibleVictims.Select(victim =>
                MenuItem.Item(victim.DisplayName, () => Give(penalty, penalized, victim.SteamId))));
            items.Add(MenuItem.Separator());
            items.Add(MenuItem.Item("No victim", () => Give(penalty, penalized, NoVictimArg)));
            return items;
        }

        private void Give(PenaltyDefinition penalty, PlayerInfo penalized, string victimSteamId) {
            _commands.Send(penalty.BuildCommand(penalized.SteamId, victimSteamId));
        }
    }
}
