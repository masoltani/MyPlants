// Tests de MyPlants/wwwroot/js/cloudErrors.js (classement des erreurs du cloud).
// Lancement, depuis la racine du dépôt : node --test "MyPlants.Tests/js/*.test.mjs"
//
// Le module est un module ES dans un dossier sans package.json : il est chargé par une URL « data: »
// pour que Node l'accepte sans rien configurer.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const source = readFileSync(new URL("../../MyPlants/wwwroot/js/cloudErrors.js", import.meta.url), "utf8");

const { classifyCloudError, cloudError, run, toCloudError } = await import(
    "data:text/javascript;base64," + Buffer.from(source).toString("base64"));

test("une requête partie sans réponse est une panne réseau", () => {
    assert.equal(classifyCloudError({ message: "TypeError: Failed to fetch" }, 0), "network");
    assert.equal(classifyCloudError({ message: "TypeError: Failed to fetch" }), "network");
});

test("les messages réseau de Firefox et de Safari sont reconnus", () => {
    assert.equal(classifyCloudError({ message: "NetworkError when attempting to fetch resource." }), "network");
    assert.equal(classifyCloudError({ message: "Load failed" }), "network");
});

test("les statuts 502, 503 et 504 sont des pannes réseau", () => {
    for (const status of [502, 503, 504]) {
        assert.equal(classifyCloudError({ message: "Application en mode hors ligne" }, status), "network");
    }
});

test("une session expirée est une erreur d'authentification", () => {
    assert.equal(classifyCloudError({ message: "JWT expired", code: "PGRST301" }, 401), "auth");
    assert.equal(classifyCloudError({ message: "autre", code: "PGRST301" }), "auth");
    assert.equal(classifyCloudError({ name: "AuthSessionMissingError", message: "x" }), "auth");
});

test("une politique RLS qui refuse est une erreur de droits", () => {
    const error = { message: "new row violates row-level security policy for table \"plants\"", code: "42501" };

    assert.equal(classifyCloudError(error, 403), "rls");
    assert.equal(classifyCloudError(error), "rls");
});

test("les autres erreurs, dont un bug JavaScript, restent inconnues", () => {
    assert.equal(classifyCloudError({ message: "column x does not exist", code: "42703" }, 400), "unknown");
    assert.equal(classifyCloudError({ message: "Erreur interne" }, 500), "unknown");
    assert.equal(classifyCloudError(new TypeError("x is undefined")), "unknown");
});

test("le réseau l'emporte sur l'authentification", () => {
    assert.equal(classifyCloudError({ name: "AuthRetryableFetchError", message: "Failed to fetch" }, 0), "network");
});

test("toCloudError étiquette le message, une seule fois", () => {
    const tagged = toCloudError({ message: "JWT expired" }, 401);

    assert.equal(tagged.message, "[cloud:auth] JWT expired");
    assert.equal(toCloudError(tagged).message, "[cloud:auth] JWT expired");
});

test("cloudError fabrique une erreur étiquetée", () => {
    assert.equal(cloudError("auth", "Une connexion est nécessaire.").message, "[cloud:auth] Une connexion est nécessaire.");
});

test("run étiquette une exception levée par la requête", async () => {
    await assert.rejects(
        run(() => Promise.reject(new TypeError("Failed to fetch"))),
        { message: "[cloud:network] Failed to fetch" });
});

test("run étiquette une erreur renvoyée par la requête", async () => {
    await assert.rejects(
        run(async () => ({ error: { message: "JWT expired", code: "PGRST301" }, status: 401 })),
        { message: "[cloud:auth] JWT expired" });
});

test("run renvoie le résultat d'une requête réussie", async () => {
    const result = await run(async () => ({ data: [1, 2], error: null, status: 200 }));

    assert.deepEqual(result.data, [1, 2]);
});
