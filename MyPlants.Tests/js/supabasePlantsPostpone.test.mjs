// Tests du report d'arrosage (E3) dans MyPlants/wwwroot/js/supabasePlants.js : la colonne postponed_until est utilisée
// quand elle existe, et ignorée (sans casser la synchronisation) tant qu'elle manque dans le cloud.

import assert from "node:assert/strict";
import { test } from "node:test";

let columnExists = true;
let selects = [];
let upserts = [];

function missingColumn() {
    return { message: "column plants.postponed_until does not exist", code: "42703" };
}

function builder() {
    const b = {};
    let selected = "";
    b.select = columns => { selected = columns; selects.push(columns); return b; };
    b.gt = () => b;
    b.order = () => b;
    b.range = () => b;
    b.upsert = payload => { upserts.push(payload); b.payload = payload; return b; };
    b.then = (resolve, reject) => {
        const failing = !columnExists
            && (selected.includes("postponed_until") || Object.hasOwn(b.payload ?? {}, "postponed_until"));
        const result = failing
            ? { data: null, error: missingColumn(), status: 400 }
            : { data: [{ id: "p1", postponed_until: columnExists ? "2026-11-30T23:00:00Z" : undefined }], error: null, status: 200 };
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

test("quand la colonne existe, elle est lue et envoyée", async () => {
    columnExists = true;
    selects = [];
    upserts = [];

    const rows = await plants.getAll();
    await plants.upsert({ id: "p1", name: "A", updatedAt: "2026-11-28T10:00:00Z", postponedUntil: "2026-11-30T00:00:00+01:00" });

    assert.match(selects[0], /postponed_until/);
    assert.equal(rows[0].postponed_until, "2026-11-30T23:00:00Z");
    assert.equal(upserts[0].postponed_until, "2026-11-29T23:00:00.000Z");
});

test("quand la colonne manque, la lecture et l'envoi se font sans elle, sans erreur", async () => {
    columnExists = false;
    selects = [];
    upserts = [];

    const rows = await plants.getAll();
    await plants.upsert({ id: "p1", name: "A", updatedAt: "2026-11-28T10:00:00Z", postponedUntil: "2026-11-30T00:00:00+01:00" });

    assert.equal(rows.length, 1);
    assert.doesNotMatch(selects.at(-1), /postponed_until/);
    assert.equal(Object.hasOwn(upserts.at(-1), "postponed_until"), false);
});
