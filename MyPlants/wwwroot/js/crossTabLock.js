// Verrou partagé entre tous les onglets et fenêtres de l'application (navigator.locks).
// Sert à ne lancer qu'une synchronisation à la fois, même si l'application est ouverte plusieurs fois.
//
// acquire(name) attend son tour, puis renvoie un jeton (> 0) : le verrou reste pris jusqu'à release(jeton).
// Renvoie 0 si l'API n'existe pas (navigateur ancien, contexte non sécurisé) : l'appelant continue alors
// sans verrou partagé, avec son verrou interne à l'onglet. Un verrou est libéré automatiquement par le
// navigateur si l'onglet qui le détient est fermé.
window.myPlantsLocks = (() => {
    const releasers = new Map();
    let nextToken = 1;

    function acquire(name) {
        if (typeof navigator === "undefined" || !navigator.locks || typeof navigator.locks.request !== "function") {
            return Promise.resolve(0);
        }

        return new Promise((resolve, reject) => {
            const request = navigator.locks.request(name, () => new Promise(release => {
                const token = nextToken++;
                releasers.set(token, release);
                resolve(token);
            }));

            // Si la demande elle-même échoue (nom refusé, page en cours de fermeture), on ne bloque personne.
            Promise.resolve(request).catch(reject);
        });
    }

    function release(token) {
        const releaseLock = releasers.get(token);
        if (!releaseLock) return;

        releasers.delete(token);
        releaseLock();
    }

    return { acquire, release };
})();
