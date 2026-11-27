// Tests de MyPlants/wwwroot/js/crossTabLock.js (verrou partagé entre onglets).
// Le script est un script classique (window.myPlantsLocks) : il est exécuté dans un contexte isolé,
// avec un faux navigator.locks qui reproduit l'exclusion mutuelle de l'API réelle.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import vm from "node:vm";

const source = readFileSync(new URL("../../MyPlants/wwwroot/js/crossTabLock.js", import.meta.url), "utf8");

// Même nom => un seul détenteur à la fois, les autres attendent dans l'ordre d'arrivée.
function fakeLocks() {
    const tails = new Map();

    return {
        request(name, callback) {
            const previous = tails.get(name) ?? Promise.resolve();
            const run = previous.then(() => callback({ name }));
            tails.set(name, run.catch(() => { }));
            return run;
        }
    };
}

function load(navigator) {
    const window = {};
    vm.runInNewContext(source, { window, navigator, Promise, Map });
    return window.myPlantsLocks;
}

const tick = () => new Promise(resolve => setImmediate(resolve));

test("sans navigator.locks, acquire renvoie 0 sans attendre", async () => {
    assert.equal(await load({}).acquire("sync"), 0);
    assert.equal(await load(undefined).acquire("sync"), 0);
});

test("un jeton positif est renvoyé quand le verrou est libre", async () => {
    const locks = load({ locks: fakeLocks() });
    const token = await locks.acquire("sync");
    assert.ok(token > 0);
    locks.release(token);
});

test("une seconde demande attend la libération de la première", async () => {
    const locks = load({ locks: fakeLocks() });
    const events = [];

    const first = await locks.acquire("sync");
    events.push("A pris");

    const second = locks.acquire("sync").then(token => { events.push("B pris"); return token; });
    await tick(); await tick();
    assert.deepEqual(events, ["A pris"], "B ne doit pas passer tant que A tient le verrou");

    locks.release(first);
    events.push("A libéré");
    const secondToken = await second;

    assert.deepEqual(events, ["A pris", "A libéré", "B pris"]);
    assert.ok(secondToken > first);
    locks.release(secondToken);
});

test("des noms différents ne s'attendent pas", async () => {
    const locks = load({ locks: fakeLocks() });
    const a = await locks.acquire("a");
    const b = await locks.acquire("b");
    assert.ok(a > 0 && b > 0);
});

test("libérer deux fois, ou un jeton inconnu, est sans effet", async () => {
    const locks = load({ locks: fakeLocks() });
    const token = await locks.acquire("sync");
    locks.release(token);
    locks.release(token);
    locks.release(9999);

    const next = await locks.acquire("sync");
    assert.ok(next > 0);
});

test("si la demande de verrou échoue, acquire échoue au lieu de bloquer", async () => {
    const locks = load({ locks: { request: () => Promise.reject(new Error("refusé")) } });
    await assert.rejects(locks.acquire("sync"), /refusé/);
});
