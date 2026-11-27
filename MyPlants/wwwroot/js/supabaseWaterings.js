import { getSupabase } from "./supabaseClient.js";
import { toIsoOrNull } from "./dates.js";
import { AUTH, cloudError, run } from "./cloudErrors.js";

// PostgREST renvoie au plus 1000 lignes par requête : on lit par pages.
const PAGE_SIZE = 1000;
const UPSERT_CHUNK_SIZE = 500;

// Lit l'identifiant de l'utilisateur dans la session locale (sans appel réseau).
// La sécurité reste assurée côté serveur par les politiques RLS.
async function requireUserId(supabase) {
    const { data, error } = await supabase.auth.getSession();

    if (error || !data.session) {
        throw cloudError(AUTH, "Une connexion est nécessaire.");
    }

    return data.session.user.id;
}

function toRow(watering, userId) {
    return {
        id: watering.id,
        user_id: userId,
        plant_id: watering.plantId,
        date: toIsoOrNull(watering.date),
        note: watering.note ?? null,
        // Suppression logique : null pour un arrosage actif, l'instant de la suppression sinon.
        deleted_at: toIsoOrNull(watering.deletedAt)
    };
}

// `since` (texte ISO, optionnel) : ne renvoie que les arrosages modifiés après cet instant (heure du serveur).
export async function getAll(since) {
    const supabase = getSupabase();
    await requireUserId(supabase);

    const rows = [];

    // Tri par id : indispensable pour que la pagination soit stable.
    for (let from = 0; ; from += PAGE_SIZE) {
        let query = supabase
            .from("waterings")
            .select("id, plant_id, date, note, updated_at, deleted_at");

        if (since) {
            query = query.gt("updated_at", since);
        }

        const { data } = await run(() => query
            .order("id")
            .range(from, from + PAGE_SIZE - 1));

        rows.push(...(data ?? []));

        if (!data || data.length < PAGE_SIZE) {
            break;
        }
    }

    return rows.map(row => ({
        id: row.id,
        plantId: row.plant_id,
        date: row.date,
        note: row.note,
        updatedAt: row.updated_at,
        // Les arrosages supprimés sont renvoyés : c'est ainsi que les autres appareils apprennent la suppression.
        deletedAt: row.deleted_at,
        isSynced: true
    }));
}

export async function upsert(watering) {
    const supabase = getSupabase();
    const userId = await requireUserId(supabase);

    await run(() => supabase
        .from("waterings")
        .upsert(toRow(watering, userId), { onConflict: "id" }));
}

// Envoi groupé : une requête pour plusieurs arrosages au lieu d'une par arrosage.
export async function upsertMany(waterings) {
    const supabase = getSupabase();
    const userId = await requireUserId(supabase);

    for (let start = 0; start < waterings.length; start += UPSERT_CHUNK_SIZE) {
        const rows = waterings
            .slice(start, start + UPSERT_CHUNK_SIZE)
            .map(watering => toRow(watering, userId));

        await run(() => supabase
            .from("waterings")
            .upsert(rows, { onConflict: "id" }));
    }
}