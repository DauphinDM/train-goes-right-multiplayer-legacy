using System;
using MelonLoader;
using TrainGoesRight.ModKit;
using TrainGoesRight.ModKit.Game;

[assembly: MelonInfo(typeof(TrainGoesRight.MultiplayerMod.MultiplayerMod),
    "Train Goes Right Multiplayer", "1.0.0", "DauphinDM")]
[assembly: MelonGame(null, null)]

namespace TrainGoesRight.MultiplayerMod
{
    /// <summary>
    /// Exposes the dormant SteamLobby/Netcode stack as simple commands.
    /// Host, invite, join by lobby ID, leave.
    /// </summary>
    public sealed class MultiplayerMod : MelonMod
    {
        private bool _registered;
        private MultiplayerUI _ui;

        public override void OnUpdate()
        {
            if (!_registered && ModKitMod.Instance?.Commands != null)
            {
                Register();
            }

            _ui?.Update();
        }

        private void Register()
        {
            var commands = ModKitMod.Instance.Commands;

            commands.Register("mp.status", "mp.status", "Show host/client/lobby state.",
                ctx => Coop.Status());

            commands.Register("mp.host", "mp.host [maxPlayers]", "Create a Steam lobby and start hosting.",
                ctx => Coop.Host(int.TryParse(ctx.Arg(0, "4"), out var max) ? max : 4));

            commands.Register("mp.join", "mp.join <lobbyId>", "Join a Steam lobby by ID.",
                ctx =>
                {
                    ctx.Require(1, "mp.join <lobbyId>");
                    return Coop.Join(ctx.Arg(0));
                });

            commands.Register("mp.invite", "mp.invite", "Open the Steam invite overlay.",
                ctx => Coop.Invite());

            commands.Register("mp.leave", "mp.leave", "Disconnect and stop hosting/joining.",
                ctx => Coop.Leave());

            commands.Register("mp.lobby", "mp.lobby", "Print the current Steam lobby ID.",
                ctx => string.IsNullOrEmpty(Coop.LobbyId) ? "No lobby" : Coop.LobbyId);

            commands.Register("mp.browse", "mp.browse [friends]", "Open the public/friend lobby browser.",
                ctx => { _ui?.OpenBrowserPage(string.Equals(ctx.Arg(0), "friends",
                    StringComparison.OrdinalIgnoreCase)); return "Lobby browser opened"; });

            _ui = new MultiplayerUI(this);
            _registered = true;
            LoggerInstance.Msg("Multiplayer commands registered: mp.host, mp.join, mp.invite, mp.leave");
        }
    }
}
