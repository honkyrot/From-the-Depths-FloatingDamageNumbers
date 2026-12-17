using System;
using HarmonyLib;
using BrilliantSkies.Ftd.DamageModels;
using UnityEngine;
using BrilliantSkies.Core.Logger;

namespace FloatingDamageNumbers
{
    /// <summary>
    /// Harmony patch intercepting Block.ApplyDamage to record damage dealt, damage type,
    /// and spatial hit coordinates on the construct.
    /// THE patch here, if the game breaks, check this first. then move onto the UI patch.
    /// </summary>
    [HarmonyPatch(typeof(Block), "ApplyDamage",
    [
        typeof(IDamageDescription),
        typeof(float)
    ])]
    internal static class CalculateDamageEvents
    {
        [HarmonyPrefix]
        private static void Prefix(Block __instance, out float __state)
        {
            // Capture pre-hit health if local numbers are enabled or we are hosting MP for clients.
            bool shouldTrack = (DamageNumberSettings.EnableDamageNumbers || BrilliantSkies.Core.Net.IsServer) && __instance != null;
            __state = shouldTrack ? __instance!.CurrentHealth : 0f;
        }

        [HarmonyPostfix]
        private static void Postfix(Block __instance, IDamageDescription? DD, float __state)
        {
            try
            {
                // In multiplayer clients, Block.ApplyDamage aborts on line 1 and does not decrement health.
                // Clients receive authoritative damage via MultiplayerHandler instead.
                if (BrilliantSkies.Core.Net.IsClient) return;

                if (!DamageNumberSettings.EnableDamageNumbers && !BrilliantSkies.Core.Net.IsServer) return;
                if (__instance == null || DD == null) return;

                float healthBefore = __state;
                float healthAfter = __instance.CurrentHealth;
                float damageDealt = healthBefore - healthAfter;

                if (damageDealt < DamageNumberSettings.MinDamageToDisplay || float.IsNaN(damageDealt) || float.IsInfinity(damageDealt))
                {
                    return;
                }

                DamageType damageType = DD.DamageType;
                MainConstruct? construct = __instance.MainConstruct as MainConstruct;
                Vector3 hitPosition = Vector3.zero;

                if (DamageNumberSettings.EnableDetailedSettings)
                {
                    // For explosions, prioritize the epicenter position if available
                    hitPosition = __instance.GameWorldPosition;
                    if (DD is ExplosionDamageDescription expDD && expDD.Position != Vector3.zero)
                    {
                        hitPosition = expDD.Position;
                    }
                }
                else
                {
                    hitPosition = construct != null ? construct.CentreOfMass : __instance.GameWorldPosition;
                }

                DamageQueueManager.RecordDamage(construct, damageType, damageDealt, hitPosition);
            }
            catch (Exception ex)
            {
                AdvLogger.LogError($"[FloatingDamageNumbers] Error in ApplyDamage Postfix: {ex}", LogOptions._AlertDevInGame);
            }
        }
    }
}

