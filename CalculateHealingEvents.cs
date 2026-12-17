using System;
using HarmonyLib;
using BrilliantSkies.Core.Logger;
using UnityEngine;

namespace FloatingDamageNumbers
{
    [HarmonyPatch(typeof(Block), nameof(Block.RepairToBlock))]
    internal static class CalculateHealingEvents
    {
        /// <summary>
        /// Captures pre-repair health so partial repairs on already-alive blocks report only the HP restored.
        /// </summary>
        [HarmonyPrefix]
        private static void Prefix(Block __instance, out float __state)
        {
            bool shouldTrack = __instance != null &&
                ((DamageNumberSettings.EnableDamageNumbers && DamageNumberSettings.ShowHealingNumbers) || BrilliantSkies.Core.Net.IsServer);
            __state = shouldTrack && __instance!.IsAlive ? __instance.CurrentHealth : 0f;
        }

        [HarmonyPostfix]
        private static void Postfix(Block __instance, bool __result, float __state)
        {
            try
            {
                // Only trigger if the repair succeeded
                if (!__result || __instance == null) return;

                // On server, continue capturing healing even if local display toggles are disabled so clients still receive broadcasts
                bool localEnabled = DamageNumberSettings.EnableDamageNumbers && DamageNumberSettings.ShowHealingNumbers;
                if (!localEnabled && !BrilliantSkies.Core.Net.IsServer) return;

                // If running as MP client and host has mod, host broadcasts authoritative events
                if (BrilliantSkies.Core.Net.IsClient && MultiplayerHandler.HostHasMod) return;

                float healAmount = __instance.CurrentHealth - __state;
                if (healAmount <= 0f || healAmount < DamageNumberSettings.MinDamageToDisplay || float.IsNaN(healAmount) || float.IsInfinity(healAmount))
                {
                    return;
                }

                MainConstruct? construct = __instance.MainConstruct as MainConstruct;
                Vector3 hitPosition = DamageNumberSettings.EnableDetailedSettings
                    ? __instance.GameWorldPosition
                    : (construct != null ? construct.CentreOfMass : __instance.GameWorldPosition);

                DamageQueueManager.RecordDamage(construct, DamageNumberSettings.HealingDamageType, healAmount, hitPosition);
            }
            catch (Exception ex)
            {
                AdvLogger.LogError($"[FloatingDamageNumbers] Error in RepairToBlock Postfix: {ex}", LogOptions._AlertDevInGame);
            }
        }
    }
}