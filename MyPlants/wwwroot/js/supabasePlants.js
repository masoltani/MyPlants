import { getSupabase } from "./supabaseClient.js";
import { toIsoOrNull } from "./dates.js";
import { AUTH, cloudError, run } from "./cloudErrors.js";

// Nombre de lignes lues par requête (limite de PostgREST).
const PAGE_SIZE = 1000;

const COLUMNS = `
    id,
    name,
    species,
    date_planted,
    last_watered,
    is_archived,
    watering_interval,
    client_updated_at,
    updated_at,
    deleted_at
`;

// Colonnes facultatives : elles n'existent dans le cloud qu'après le script correspondant de supabase/proposals/.
// Tant qu'une colonne manque, on travaille sans elle (la valeur reste alors sur l'appareil) au lieu de casser
// la synchronisation : la première erreur qui la nomme la fait écarter pour la suite de la session.
const OPTIONAL_COLUMNS = [
    { column: "postponed_until", toCloud: plant => toIsoOrNull(plant.postponedUntil) }, // E3
    { column: "is_outdoor", toCloud: plant => plant.isOutdoor ?? null }                  // G1
];

const unsupported = new Set();

function supportedOptionalColumns() {
    return OPTIONAL_COLUMNS.filter(entry => !unsupported.has(entry.column));
}

function columns() {
    return [COLUMNS, ...supportedOptionalColumns().map(entry => entry.column)].join(",\n    ");
}

// La colonne facultative nommée par l'erreur, si elle est encore utilisée.
function missingOptionalColumn(error) {
    const message = String(error?.message ?? "");

    return supportedOptionalColumns().find(entry => message.includes(entry.column));
}

// Lit l'identifiant de l'utilisateur dans la session locale (sans appel réseau).
// La sécurité reste assurée côté serveur par les politiques RLS.
async function requireUserId(supabase) {
    const { data, error } = await supabase.auth.getSession();

    if (error || !data.session) {
        throw cloudError(AUTH, "Une connexion est nécessaire.");
    }

    return data.session.user.id;
}

// Renvoie aussi les plantes supprimées : c'est ce qui propage une suppression
// faite sur un appareil vers les autres.
// `since` (texte ISO, optionnel) : ne renvoie que les plantes modifiées après cet instant (heure du serveur).
export async function getAll(since) {
    const supabase = getSupabase();
    await requireUserId(supabase);

    const rows = [];

    // PostgREST renvoie au plus 1000 lignes par requête : on lit par pages, avec un tri stable.
    for (let from = 0; ; from += PAGE_SIZE) {
        let query = supabase.from("plants").select(columns());

        if (since) {
            query = query.gt("updated_at", since);
        }

        let data;

        try {
            ({ data } = await run(() => query
                .order("updated_at", { ascending: true })
                .order("id", { ascending: true })
                .range(from, from + PAGE_SIZE - 1)));
        } catch (error) {
            const missing = missingOptionalColumn(error);

            if (!missing) {
                throw error;
            }

            unsupported.add(missing.column);

            return getAll(since);
        }

        rows.push(...(data ?? []));

        if (!data || data.length < PAGE_SIZE) {
            break;
        }
    }

    return rows;
}

export async function upsert(plant) {
    const supabase = getSupabase();
    const userId = await requireUserId(supabase);

    for (;;) {
        const row = {
            id: plant.id,
            user_id: userId,
            name: plant.name ?? null,
            species: plant.species ?? null,
            date_planted: toIsoOrNull(plant.datePlanted),
            last_watered: toIsoOrNull(plant.lastWatered),
            is_archived: plant.isArchived ?? false,
            watering_interval: plant.wateringInterval ?? null,
            client_updated_at: plant.updatedAt,
            deleted_at: plant.deletedAt ?? null
        };

        for (const entry of supportedOptionalColumns()) {
            row[entry.column] = entry.toCloud(plant);
        }

        try {
            await run(() => supabase
                .from("plants")
                .upsert(row, { onConflict: "id" }));

            return;
        } catch (error) {
            const missing = missingOptionalColumn(error);

            if (!missing) {
                throw error;
            }

            unsupported.add(missing.column);
        }
    }
}
