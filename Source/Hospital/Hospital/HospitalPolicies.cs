using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Hospital;

/// <summary>
/// A copy of everything the player configured in the Hospital Policies window. The hospital itself
/// is a map component, so without this a gravship would lose its settings with every new map.
/// </summary>
public class HospitalPolicies : IExposable
{
    private bool openForBusiness;
    private bool massCasualties;
    private bool acceptSurgery;
    private bool acceptDanger;
    private List<bool> openingHours = new List<bool>();
    private List<RecipeDef> refusedOperations = new List<RecipeDef>();
    private List<HediffDef> refusedDiseases = new List<HediffDef>();
    private List<FactionDef> refusedFactions = new List<FactionDef>();
    private FoodPolicy foodPolicy;
    private DrugPolicy drugPolicy;

    public HospitalPolicies()
    {
        // Required for loading
    }

    public HospitalPolicies(HospitalMapComponent hospital)
    {
        openForBusiness = hospital.openForBusiness;
        massCasualties = hospital.MassCasualties;
        acceptSurgery = hospital.AcceptSurgery;
        acceptDanger = hospital.AcceptDanger;
        openingHours = hospital.openingHours.ToList();
        refusedOperations = hospital.refusedOperations.ToList();
        refusedDiseases = hospital.refusedDiseases.ToList();
        refusedFactions = hospital.refusedFactions.ToList();
        foodPolicy = hospital.PatientFoodPolicy;
        drugPolicy = hospital.PatientDrugPolicy;
    }

    public void ApplyTo(HospitalMapComponent hospital)
    {
        hospital.openForBusiness = openForBusiness;
        hospital.MassCasualties = massCasualties;
        hospital.AcceptSurgery = acceptSurgery;
        hospital.AcceptDanger = acceptDanger;
        if (openingHours.Count == hospital.openingHours.Count) hospital.openingHours = openingHours.ToList();
        hospital.refusedOperations = refusedOperations.ToList();
        hospital.refusedDiseases = refusedDiseases.ToList();
        hospital.refusedFactions = refusedFactions.ToList();
        // the policies can be deleted while the ship is travelling
        if (Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Contains(foodPolicy)) hospital.PatientFoodPolicy = foodPolicy;
        if (Current.Game.drugPolicyDatabase.AllPolicies.Contains(drugPolicy)) hospital.PatientDrugPolicy = drugPolicy;
    }

    public bool SameAs(HospitalPolicies other)
    {
        return openForBusiness == other.openForBusiness
               && massCasualties == other.massCasualties
               && acceptSurgery == other.acceptSurgery
               && acceptDanger == other.acceptDanger
               && openingHours.SequenceEqual(other.openingHours)
               && refusedOperations.SequenceEqual(other.refusedOperations)
               && refusedDiseases.SequenceEqual(other.refusedDiseases)
               && refusedFactions.SequenceEqual(other.refusedFactions)
               && foodPolicy == other.foodPolicy
               && drugPolicy == other.drugPolicy;
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref openForBusiness, "openForBusiness");
        Scribe_Values.Look(ref massCasualties, "massCasualties");
        Scribe_Values.Look(ref acceptSurgery, "acceptSurgery");
        Scribe_Values.Look(ref acceptDanger, "acceptDanger");
        Scribe_Collections.Look(ref openingHours, "openingHours", LookMode.Value);
        Scribe_Collections.Look(ref refusedOperations, "refusedOperations", LookMode.Def);
        Scribe_Collections.Look(ref refusedDiseases, "refusedDiseases", LookMode.Def);
        Scribe_Collections.Look(ref refusedFactions, "refusedFactions", LookMode.Def);
        Scribe_References.Look(ref foodPolicy, "foodPolicy");
        Scribe_References.Look(ref drugPolicy, "drugPolicy");
        openingHours ??= new List<bool>();
        refusedOperations ??= new List<RecipeDef>();
        refusedDiseases ??= new List<HediffDef>();
        refusedFactions ??= new List<FactionDef>();
    }
}

/// <summary>
/// Holds the hospital policies of gravships that are travelling, so they survive a save made
/// between launch and landing. Keyed by the thing id of the grav engine.
/// </summary>
public class GravshipHospitalPolicies : GameComponent
{
    private Dictionary<int, HospitalPolicies> travelling = new Dictionary<int, HospitalPolicies>();

    public GravshipHospitalPolicies(Game game)
    {
    }

    public void ShipLaunched(Thing engine, Map map)
    {
        var hospital = map?.GetComponent<HospitalMapComponent>();
        if (engine == null || hospital == null) return;
        travelling[engine.thingIDNumber] = new HospitalPolicies(hospital);
    }

    public void ShipLanded(Thing engine, Map map)
    {
        if (engine == null || !travelling.TryGetValue(engine.thingIDNumber, out var policies)) return;
        travelling.Remove(engine.thingIDNumber);

        var hospital = map?.GetComponent<HospitalMapComponent>();
        if (hospital == null) return;
        // Landing at a colony that has its own hospital settings: those win.
        var untouched = new HospitalPolicies(new HospitalMapComponent(map));
        if (new HospitalPolicies(hospital).SameAs(untouched)) policies.ApplyTo(hospital);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref travelling, "travellingHospitalPolicies", LookMode.Value, LookMode.Deep);
        travelling ??= new Dictionary<int, HospitalPolicies>();
    }
}
