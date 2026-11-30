// Colonnes facultatives de supabasePlants.js (postponed_until pour E3, is_outdoor pour G1) : utilisées quand elles
// existent dans le cloud, écartées une par une (sans casser la synchronisation) tant qu'elles manquent.
// L'état « colonne absente » est mémorisé par le module : les tests se suivent dans cet ordre.

import assert from "node:assert/strict";
import { test } from "node:test";

let missing = new Set();
let selects = [];
let upserts = [];

function builder() {
    const b = {};
    let selected = "";
    b.select = columns => { selected = columns; selects.push(columns); return b; };
    b.gt = () => b;
    b.order = () => b;
    b.range = () => b;
    b.upsert = payload => { upserts.push(payload); b.payload = payload; return b; };
    b.then = (resolve, reject) => {
        const absent = [...missing].find(column =>
            selected.includes(column) || Object.hasOwn(b.payload ?? {}, column));
        const result = absent
            ? { data: null, error: { message: `Could not find the '${absent}' column of 'plants' in the schema cache`, code: "PGRST204" }, status: 400 }
            : { data: [{ id: "p1" }], error: null, status: 200 };
        return Promise.resolve(result).then(resolve, reject);
    };
    return b;
}

globalThis.window = {
    supabase: {
        createClient: () => ({
            auth: { getSession: async () => ({ data: { session: { user: { id: "u1" } } }, error: null }) },
            from: () => builder()
        })
    }
};

const base = new URL("../../MyPlants/wwwroot/js/", import.meta.url);
const client = await import(new URL("supabaseClient.js", base).href);
const plants = await import(new URL("supabasePlants.js", base).href);
client.initialize("https://x.supabase.co", "key");

const plant = { id: "p1", name: "A", updatedAt: "2026-11-29T10:00:00Z", isOutdoor: true, postponedUntil: "2026-12-01T00:00:00+01:00" };

test("quand les colonnes existent, elles sont lues et envoyées", async () => {
    missing = new Set();
    selects = [];
    upserts = [];

    await plants.getAll();
    await plants.upsert(plant);

    assert.match(selects[0], /is_outdoor/);
    assert.match(selects[0], /postponed_until/);
    assert.equal(upserts[0].is_outdoor, true);
    assert.equal(upserts[0].postponed_until, new Date("2026-12-01T00:00:00+01:00").toISOString());
});

test("sans la colonne is_outdoor seule, l'autre colonne reste utilisée", async () => {
    missing = new Set(["is_outdoor"]);
    selects = [];
    upserts = [];

    await plants.upsert(plant);
    await plants.getAll();

    assert.equal(Object.hasOwn(upserts.at(-1), "is_outdoor"), false);
    assert.equal(Object.hasOwn(upserts.at(-1), "postponed_until"), true);
    assert.doesNotMatch(selects.at(-1), /is_outdoor/);
    assert.match(selects.at(-1), /postponed_until/);
});

test("sans aucune des deux colonnes, la lecture et l'envoi fonctionnent quand même", async () => {
    missing = new Set(["is_outdoor", "postponed_until"]);
    selects = [];
    upserts = [];

    const rows = await plants.getAll();
    await plants.upsert(plant);

    assert.equal(rows.length, 1);
    assert.doesNotMatch(selects.at(-1), /is_outdoor|postponed_until/);
    assert.equal(Object.hasOwn(upserts.at(-1), "is_outdoor"), false);
    assert.equal(Object.hasOwn(upserts.at(-1), "postponed_until"), false);
});

test("une autre erreur du cloud n'est pas avalée", async () => {
    // Plus aucune colonne facultative n'est active : toute erreur qui nomme une colonne obligatoire remonte.
    missing = new Set(["name"]);

    await assert.rejects(() => plants.upsert(plant), /cloud:unknown/);
});
