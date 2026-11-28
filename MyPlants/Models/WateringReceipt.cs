namespace MyPlants.Models;

/// <summary>
/// Trace d'un arrosage qui vient d'être enregistré : ce qu'il faut pour l'annuler juste après (D2).
/// </summary>
/// <param name="PlantId">Plante arrosée.</param>
/// <param name="WateringId">Arrosage créé.</param>
/// <param name="Date">Date de cet arrosage.</param>
/// <param name="PreviousLastWatered">Dernier arrosage de la plante avant celui-ci (null si aucun).</param>
/// <param name="PreviousPostponedUntil">Report en cours avant cet arrosage (E3), à remettre si on annule.</param>
public sealed record WateringReceipt(Guid PlantId, Guid WateringId, DateTime Date, DateTime? PreviousLastWatered, DateTime? PreviousPostponedUntil = null);
