using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Hospital.Utilities;

/// <summary>
/// Applies the hospital's drug policy to patients. Patients are guests that stay in bed, so they
/// cannot fetch scheduled drugs like colonists do. Instead a doctor gets an "administer" medical
/// bill whenever a dose is due. Only the scheduled part of the policy applies (frequency, mood and
/// recreation thresholds), not the addiction/recreation/inventory columns.
/// </summary>
public static class PatientDrugUtility
{
    public static void UpdatePatient(Pawn pawn, PatientData patientData, DrugPolicy policy)
    {
        if (!pawn.Spawned || pawn.Dead) return; // still in the drop pod, or being carried

        if (patientData.DrugBill != null)
        {
            if (!pawn.health.surgeryBills.Bills.Contains(patientData.DrugBill))
            {
                // Given, or removed by the player. A removed dose is skipped until the next
                // interval, otherwise it would reappear right away.
                RecordDose(patientData, patientData.DrugBill.recipe);
                patientData.DrugBill = null;
            }
            else if (!IsBeingAdministered(pawn, patientData.DrugBill)
                     && !IsStillWanted(pawn, patientData, policy))
            {
                CancelDrugBill(pawn, patientData);
            }
            return; // one dose at a time
        }

        // wait until the patient is in bed, that is where the doctor can treat them
        if (policy == null || !pawn.InBed() || !NeedsOtherCare(pawn, patientData)) return;

        for (int i = 0; i < policy.Count; i++)
        {
            DrugPolicyEntry entry = policy[i];
            if (!IsDoseDue(pawn, patientData, entry)) continue;
            RecipeDef recipe = AdministerRecipeFor(pawn, entry.drug);
            if (recipe == null || !recipe.AvailableNow || !recipe.Worker.AvailableOnNow(pawn)) continue;

            // Not through HealthCardUtility.CreateSurgeryBill: that is the player's entry point,
            // which shows warnings and which other mods extend with dialogs.
            var bill = new Bill_Medical(recipe, new List<Thing>());
            pawn.health.surgeryBills.AddBill(bill);
            patientData.DrugBill = bill;
            return;
        }
    }

    // Any administered dose counts, so one the player ordered by hand also restarts the interval.
    public static void RecordDose(PatientData patientData, RecipeDef recipe)
    {
        ThingDef drug = DrugOf(recipe);
        if (drug != null) patientData.LastDrugTicks[drug] = GenTicks.TicksGame;
    }

    public static void CancelDrugBill(Pawn pawn, PatientData patientData)
    {
        Bill bill = patientData.DrugBill;
        patientData.DrugBill = null;
        if (bill != null && pawn.health?.surgeryBills?.Bills.Contains(bill) == true)
        {
            pawn.health.surgeryBills.Delete(bill);
        }
    }

    private static bool IsDoseDue(Pawn pawn, PatientData patientData, DrugPolicyEntry entry)
    {
        if (entry?.drug == null || !entry.allowScheduled) return false;
        if (patientData.LastDrugTicks.TryGetValue(entry.drug, out int lastTick)
            && GenTicks.TicksGame - lastTick < entry.daysFrequency * GenDate.TicksPerDay) return false;
        if (entry.onlyIfMoodBelow < 1f && pawn.needs?.mood != null
            && pawn.needs.mood.CurLevelPercentage >= entry.onlyIfMoodBelow) return false;
        if (entry.onlyIfJoyBelow < 1f && pawn.needs?.joy != null
            && pawn.needs.joy.CurLevelPercentage >= entry.onlyIfJoyBelow) return false;
        if (!pawn.CanTakeDrug(entry.drug)) return false; // teetotalers and the like
        if (pawn.health.hediffSet.HasHediff(HediffDefOf.DrugOverdose)) return false;
        return InStock(pawn.Map, entry.drug);
    }

    private static bool IsStillWanted(Pawn pawn, PatientData patientData, DrugPolicy policy)
    {
        ThingDef drug = DrugOf(patientData.DrugBill.recipe);
        if (drug == null || policy == null || !InStock(pawn.Map, drug)) return false;
        bool scheduled = false;
        for (int i = 0; i < policy.Count; i++)
        {
            if (policy[i].drug == drug && policy[i].allowScheduled) scheduled = true;
        }
        return scheduled && NeedsOtherCare(pawn, patientData);
    }

    // Mirrors Trigger_SentAway, but ignores our own bill: an unfinished dose must never keep a
    // cured patient in the hospital.
    private static bool NeedsOtherCare(Pawn pawn, PatientData patientData)
    {
        if (patientData.HasPendingSurgeryBill) return true;
        if (pawn.health.surgeryBills.Bills.Any(b => b != patientData.DrugBill)) return true;
        if (pawn.health.healthState != PawnHealthState.Mobile) return true;
        if (pawn.health.HasHediffsNeedingTend()) return true;

        // ShouldSeekMedicalRest is also true for a pawn with an active medical bill
        Bill bill = patientData.DrugBill;
        if (bill == null) return HealthAIUtility.ShouldSeekMedicalRest(pawn);
        bool wasSuspended = bill.suspended;
        bill.suspended = true;
        try
        {
            return HealthAIUtility.ShouldSeekMedicalRest(pawn);
        }
        finally
        {
            bill.suspended = wasSuspended;
        }
    }

    // A doctor may be carrying the last dose, in which case it no longer shows up as stock.
    private static bool IsBeingAdministered(Pawn pawn, Bill bill)
    {
        return pawn.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Any(p => p.CurJob?.bill == bill);
    }

    private static bool InStock(Map map, ThingDef drug)
    {
        return map.listerThings.ThingsOfDef(drug)
            .Any(t => !t.IsForbidden(Faction.OfPlayer) && !t.Position.Fogged(map));
    }

    private static RecipeDef AdministerRecipeFor(Pawn pawn, ThingDef drug)
    {
        return pawn.def.AllRecipes.FirstOrDefault(recipe => DrugOf(recipe) == drug);
    }

    private static ThingDef DrugOf(RecipeDef recipe)
    {
        if (recipe == null || !typeof(Recipe_AdministerIngestible).IsAssignableFrom(recipe.workerClass)) return null;
        if (recipe.ingredients.NullOrEmpty() || !recipe.ingredients[0].IsFixedIngredient) return null;
        return recipe.ingredients[0].FixedIngredient;
    }
}
