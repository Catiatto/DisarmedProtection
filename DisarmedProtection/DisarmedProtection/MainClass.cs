using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using InventorySystem.Disarming;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MapGeneration;
using PlayerRoles;
using PlayerRoles.PlayableScps.Scp3114;
using PlayerRoles.PlayableScps.Scp953;
using PlayerRoles.PlayableScps.Scp953.Disguises;
using PlayerStatsSystem;
using Utils.NonAllocLINQ;
using Log = LabApi.Features.Console.Logger;

namespace DisarmedProtection
{
    public class MainClass : Plugin<Config>
    {
        public override void Enable()
        {
            PlayerEvents.Cuffing += this.OnPlayerCuffing;
            PlayerEvents.Hurting += this.OnPlayerHurting;
            PlayerEvents.Uncuffing += this.OnPlayerUncuffing;
        }

        public override void Disable()
        {
            PlayerEvents.Cuffing -= this.OnPlayerCuffing;
            PlayerEvents.Hurting -= this.OnPlayerHurting;
            PlayerEvents.Uncuffing -= this.OnPlayerUncuffing;
        }

        public void OnPlayerCuffing(PlayerCuffingEventArgs ev)
        {
            if (Config.DisarmLimit > 0 && DisarmedPlayers.Entries.Count(p => p.Disarmer == ev.Player.NetworkId) >= Config.DisarmLimit)
            {
                ev.Player.SendHint(Config.DisarmLimitMessage, 5);
                Log.Debug($"Player {ev.Player.Nickname} has reached the limit disarmed people.", Config.Debug);
                ev.IsAllowed = false;
            }
        }

        public void OnPlayerHurting(PlayerHurtingEventArgs ev)
        {
            RoleTypeId disarmeeRole = this.GetVisibleRole(ev.Player);
            if ((!Server.FriendlyFire || Config.ProtectionOnFf)
            && ev.DamageHandler is not Scp018DamageHandler
            && ev.Player.IsDisarmed && (ev.Attacker?.IsHuman ?? false)
            && (Config.ProtectedRoles?.TryGetValue(disarmeeRole, out var settings) ?? false)
            && (settings?.TryGetValue(ev.Attacker.Team, out HashSet<FacilityZone> zones) ?? false) && zones.Contains(ev.Player.Zone)
            && (Config.ProtectionDistance <= 0 || ev.Player.DisarmedBy != null && (ev.Player.Position - ev.Player.DisarmedBy.Position).sqrMagnitude <= Config.ProtectionDistance))
            {
                Log.Debug($"Player {ev.Player.Nickname} ({ev.Player.Role}) is protected against damage from player {ev.Attacker.Nickname} ({ev.Attacker.Team}) in {ev.Player.Room.Zone} zone.", Config.Debug);
                ev.IsAllowed = false;
            }
        }

        public void OnPlayerUncuffing(PlayerUncuffingEventArgs ev)
        {
            if (ev.Target.DisarmedBy == null && !Config.RaDisarmedRelease || ev.Target.DisarmedBy != null && !(ev.Target.DisarmedBy == ev.Player || Config.AnyoneRelease))
            {
                ev.Player.SendHint(Config.ReleaseFailMessage, 5);
                Log.Debug($"Player {ev.Player.Nickname} can't release any player disarmed via RA console.", Config.Debug);
                ev.IsAllowed = false;
            }
        }

        private RoleTypeId GetVisibleRole(Player player)
        {
            if (player.RoleBase is Scp3114Role skeleton)
            {
                return Config.DisguiseProtection ? skeleton.CurIdentity.StolenRole : player.Role;
            }
            if (player.RoleBase is Scp953Role fox)
            {
                Scp953RoleDisguise disguisedRole = fox.TargetDisguiseSafe as Scp953RoleDisguise;
                bool eyesGlowing = player.ReferenceHub.playerStats.GetModule<EssenceStat>().TimeSinceFull > 60f;
                return Config.DisguiseProtection && !eyesGlowing ? disguisedRole.TargetRole : player.Role;
            }
            return player.Role;
        }

        public override string Name { get; } = "DisarmedProtection";
        public override string Description { get; } = null;
        public override string Author { get; } = "Catiatto";
        public override Version Version { get; } = new(2, 0, 0);
        public override Version RequiredApiVersion { get; } = new(LabApiProperties.CompiledVersion);
    }
}
