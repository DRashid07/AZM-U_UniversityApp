// Blazor şablonundakı (və V7-dəki) məntiq: dialoqu göstər/gizlət, "yenidən cəhd" və "bərpa et" düymələri.
// Zəif internetdə əlaqə tez-tez qısa kəsilir. Bildiriş səhifəni bağlamır (showModal yox): prerender olunmuş cədvəl və
// elanlar oxunmağa davam edir. «open» atributu birbaşa qoyulur — show() fokusu dialoqa çəkir və yazılan formadan kursor
// qaçırdı. İnternet qayıdanda (online) növbəti cəhdi gözləmədən yenidən qoşulur.
const reconnectModal = document.getElementById("components-reconnect-modal");
reconnectModal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);

document.getElementById("components-reconnect-button").addEventListener("click", retry);
document.getElementById("components-resume-button").addEventListener("click", resume);

function handleReconnectStateChanged(event) {
    if (event.detail.state === "show") {
        reconnectModal.setAttribute("open", "");
    } else if (event.detail.state === "hide") {
        reconnectModal.close();
    } else if (event.detail.state === "failed") {
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
        window.addEventListener("online", retry);
    } else if (event.detail.state === "rejected") {
        location.reload();
    }
}

async function retry() {
    document.removeEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    window.removeEventListener("online", retry);

    try {
        // true — bərpa olundu; false — server cavab verdi, amma circuit artıq yoxdur; istisna — server əlçatmazdır.
        const successful = await Blazor.reconnect();
        if (!successful) {
            const resumeSuccessful = await Blazor.resumeCircuit();
            if (!resumeSuccessful) {
                location.reload();
            } else {
                reconnectModal.close();
            }
        }
    } catch {
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
        window.addEventListener("online", retry);
    }
}

async function resume() {
    try {
        const successful = await Blazor.resumeCircuit();
        if (!successful) {
            location.reload();
        }
    } catch {
        reconnectModal.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
    }
}

async function retryWhenDocumentBecomesVisible() {
    if (document.visibilityState === "visible") {
        await retry();
    }
}
