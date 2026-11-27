// Tests de la suppression logique des arrosages dans MyPlants/wwwroot/js/supabaseWaterings.js (D3) :
// les arrosages supprimés sont lus (c'est ainsi que les autres appareils apprennent la suppression)
// et deleted_at est envoyé avec l'arrosage.

import assert from "node:assert/strict";
import { test } from "node:test";

let rows = [];
let lastUpsert;
let selected;
let filteredOnDeletedAt = false;

function builder() {
    const b = {};
    b.select = columns => { selected = columns; return b; };
    b.is = () => { filteredOnDeletedAt = true; return b; };
    b.gt = () => b;
    b.order = () => b;
    b.range = () => b;
    b.upsert = payload => { lastUpsert = payload; return b; };
    b.then = (resolve, reject) => Promise.resolve({ data: rows, error: null, status: 200 }).then(resolve, reject);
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
const waterings = await import(new URL("supabaseWaterings.js", base).href);
client.initialize("https://x.supabase.co", "key");

test("getAll lit aussi les arrosages supprimés et expose deletedAt", async () => {
    rows = [
        { id: "a", plant_id: "p", date: "2026-11-01T08:00:00Z", note: null, updated_at: "2026-11-02T00:00:00Z", deleted_at: null },
        { id: "b", plant_id: "p", date: "2026-11-03T08:00:00Z", note: null, updated_at: "2026-11-04T00:00:00Z", deleted_at: "2026-11-04T00:00:00Z" }
    ];
    filteredOnDeletedAt = false;

    const result = await waterings.getAll();

    assert.match(selected, /deleted_at/);
    assert.equal(filteredOnDeletedAt, false, "les suppressions doivent être lues, pas filtrées");
    assert.equal(result.length, 2);
    assert.equal(result[0].deletedAt, null);
    assert.equal(result[1].deletedAt, "2026-11-04T00:00:00Z");
    assert.ok(result.every(entry => entry.isSynced === true));
});

test("upsertMany envoie deleted_at pour un arrosage supprimé et null pour un arrosage actif", async () => {
    await waterings.upsertMany([
        { id: "a", plantId: "p", date: "2026-11-01T08:00:00Z", note: null },
        { id: "b", plantId: "p", date: "2026-11-03T08:00:00Z", note: null, deletedAt: "2026-11-04T10:00:00Z" }
    ]);

    assert.equal(lastUpsert.length, 2);
    assert.equal(lastUpsert[0].deleted_at, null);
    assert.equal(lastUpsert[1].deleted_at, "2026-11-04T10:00:00.000Z");
});

test("upsert d'un seul arrosage envoie aussi deleted_at", async () => {
    await waterings.upsert({ id: "c", plantId: "p", date: "2026-11-05T08:00:00Z", deletedAt: "2026-11-06T10:00:00Z" });

    assert.equal(lastUpsert.deleted_at, "2026-11-06T10:00:00.000Z");
});
