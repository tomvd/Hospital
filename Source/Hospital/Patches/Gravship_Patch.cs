#if !RW15
// Gravships were added in 1.6
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Hospital.Patches;

/// <summary>
/// Take the hospital policies along when a gravship moves to another map. They used to reset,
/// leaving the hospital closed after every launch.
/// </summary>
[HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.GenerateGravship))]
public static class GravshipLaunch_Patch
{
    // Prefix, because the engine has already left the map afterwards.
    [HarmonyPrefix]
    public static void Prefix(Building_GravEngine engine)
    {
        Current.Game.GetComponent<GravshipHospitalPolicies>()?.ShipLaunched(engine, engine?.Map);
    }
}

[HarmonyPatch(typeof(GravshipPlacementUtility), nameof(GravshipPlacementUtility.PlaceGravshipInMap))]
public static class GravshipLanding_Patch
{
    // Prefix, so this does not rely on the gravship still holding its engine after placement.
    [HarmonyPrefix]
    public static void Prefix(Gravship gravship, Map map)
    {
        Current.Game.GetComponent<GravshipHospitalPolicies>()?.ShipLanded(gravship?.Engine, map);
    }
}
#endif
