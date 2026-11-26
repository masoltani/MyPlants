// Erreurs du cloud (Supabase) classées par type, pour que l'application distingue une panne réseau
// d'une vraie erreur (session expirée, droits refusés, bug) sans deviner d'après le texte du message.
//
// Contrat avec le C# (Businesses/CloudErrorClassifier.cs) : toute erreur levée vers .NET commence par
// une étiquette « [cloud:<code>] », où <code> vaut network, auth, rls ou unknown.

export const NETWORK = "network";
export const AUTH = "auth";
export const RLS = "rls";
export const UNKNOWN = "unknown";

const TAG = /^\[cloud:(network|auth|rls|unknown)\]/;

// Statuts HTTP d'un serveur injoignable. 0 : requête partie sans réponse ; 503 : réponse « hors ligne »
// fabriquée par le service worker quand le réseau est coupé.
const UNREACHABLE_STATUSES = new Set([0, 502, 503, 504]);

// Messages des navigateurs quand fetch() échoue (Chrome, Firefox, Safari).
const NETWORK_MESSAGE = /failed to fetch|networkerror|network request failed|load failed|fetch failed/i;

// PGRST301 à PGRST303 : jeton de session absent, expiré ou invalide.
const AUTH_CODES = new Set(["PGRST301", "PGRST302", "PGRST303"]);
const AUTH_MESSAGE = /\bjwt\b|auth session missing/i;

// 42501 : insufficient_privilege (PostgreSQL), renvoyé quand une politique RLS refuse l'accès.
const RLS_MESSAGE = /row-level security|permission denied/i;

function messageOf(error) {
    return String(error?.message ?? error ?? "");
}

// `status` : statut HTTP de la réponse, quand on le connaît.
export function classifyCloudError(error, status) {
    const message = messageOf(error);
    const code = String(error?.code ?? "");

    // Le réseau d'abord : une session qui n'a pas pu être renouvelée faute de réseau n'est pas une erreur d'accès.
    if (UNREACHABLE_STATUSES.has(status) || NETWORK_MESSAGE.test(message)) {
        return NETWORK;
    }

    if (status === 401
        || AUTH_CODES.has(code)
        || AUTH_MESSAGE.test(message)
        || error?.name === "AuthSessionMissingError") {
        return AUTH;
    }

    if (status === 403 || code === "42501" || RLS_MESSAGE.test(message)) {
        return RLS;
    }

    return UNKNOWN;
}

// Erreur portant son type en tête de message ; une erreur déjà étiquetée est renvoyée telle quelle.
export function toCloudError(error, status) {
    const message = messageOf(error);

    if (TAG.test(message)) {
        return error instanceof Error ? error : new Error(message);
    }

    return new Error(`[cloud:${classifyCloudError(error, status)}] ${message}`);
}

export function cloudError(code, message) {
    return new Error(`[cloud:${code}] ${message}`);
}

// Exécute une requête Supabase : renvoie son résultat, ou lève une erreur étiquetée si elle a échoué
// (qu'elle ait levé une exception ou renvoyé { error }).
export async function run(operation) {
    let result;

    try {
        result = await operation();
    } catch (thrown) {
        throw toCloudError(thrown);
    }

    if (result?.error) {
        throw toCloudError(result.error, result.status);
    }

    return result;
}
