// Voce (Web Speech API), microfono e scorciatoie da tastiera.
// Sintesi vocale e registrazione restano sul computer. Il riconoscimento vocale invece è del browser:
// in Chrome l'audio va ai server di Google, in Safari alla dettatura Apple. Per questo è spento finché
// non lo si attiva nelle Impostazioni.
const LOCALI = { de: 'de-DE', fr: 'fr-FR' };
let voci = [];

function aggiornaVoci() {
  if ('speechSynthesis' in window) voci = speechSynthesis.getVoices();
}
if ('speechSynthesis' in window) {
  aggiornaVoci();
  speechSynthesis.addEventListener('voiceschanged', aggiornaVoci);
}

function scegliVoce(lingua) {
  const locale = LOCALI[lingua];
  const norm = (v) => v.lang.replace('_', '-');
  const adatte = voci.filter((v) => norm(v).startsWith(lingua));
  // Sul Mac le voci "Premium"/"Migliorata" sono molto più naturali: scaricale da
  // Impostazioni di Sistema → Accessibilità → Contenuto letto ad alta voce.
  return (
    adatte.find((v) => norm(v) === locale && /premium|enhanced|migliorat/i.test(v.name)) ||
    adatte.find((v) => norm(v) === locale) ||
    adatte[0] || null
  );
}

export function vocePresente(lingua) {
  aggiornaVoci();
  return !!scegliVoce(lingua);
}

/** Legge il testo; la promessa si chiude quando ha finito di parlare. */
export function parla(testo, lingua, velocita) {
  if (!('speechSynthesis' in window)) return Promise.resolve();
  speechSynthesis.cancel();
  return new Promise((fine) => {
    const u = new SpeechSynthesisUtterance(testo.replace(/\.\.\./g, '…'));
    u.lang = LOCALI[lingua] || lingua;
    const voce = scegliVoce(lingua);
    if (voce) u.voice = voce;
    u.rate = velocita || 0.9;
    u.onend = () => fine();
    u.onerror = () => fine();
    // Alcune voci non segnalano la fine: dopo un tempo ragionevole si va avanti comunque.
    setTimeout(fine, 3000 + (testo.length * 160) / (velocita || 0.9));
    speechSynthesis.speak(u);
  });
}

export function zitto() {
  if ('speechSynthesis' in window) speechSynthesis.cancel();
}

// ---------- Microfono ----------

let registratore = null;
let pezzi = [];
let ultimaRegistrazione = null;
let riconoscitore = null;
let testoRiconosciuto = '';

export function riconoscimentoDisponibile() {
  return !!(window.SpeechRecognition || window.webkitSpeechRecognition);
}

/** Avvia la registrazione e, se richiesto e disponibile, il riconoscimento vocale. Restituisce un messaggio d'errore o null. */
export async function iniziaRegistrazione(lingua, riconosci) {
  try {
    const flusso = await navigator.mediaDevices.getUserMedia({ audio: true });
    pezzi = [];
    registratore = new MediaRecorder(flusso);
    registratore.ondataavailable = (e) => e.data.size && pezzi.push(e.data);
    registratore.start();
  } catch (e) {
    return 'Non riesco ad accedere al microfono: consenti l\'accesso nel browser e nelle Impostazioni di Sistema → Privacy → Microfono.';
  }

  testoRiconosciuto = '';
  const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (riconosci && SR) {
    try {
      riconoscitore = new SR();
      riconoscitore.lang = LOCALI[lingua] || lingua;
      riconoscitore.interimResults = false;
      riconoscitore.continuous = true;
      riconoscitore.onresult = (e) => {
        testoRiconosciuto = Array.from(e.results).map((r) => r[0].transcript).join(' ').trim();
      };
      riconoscitore.onerror = () => {};
      riconoscitore.start();
    } catch {
      riconoscitore = null;
    }
  }
  return null;
}

/** Ferma tutto; restituisce il testo riconosciuto (stringa vuota se non disponibile). */
export async function fermaRegistrazione() {
  const finito = new Promise((fine) => {
    if (!registratore || registratore.state === 'inactive') return fine();
    registratore.onstop = () => fine();
    registratore.stop();
  });

  if (riconoscitore) {
    const chiuso = new Promise((fine) => {
      riconoscitore.onend = () => fine();
      setTimeout(fine, 1500);
    });
    try { riconoscitore.stop(); } catch { /* già fermo */ }
    await chiuso;
    riconoscitore = null;
  }

  await finito;
  registratore?.stream.getTracks().forEach((t) => t.stop());
  registratore = null;

  if (ultimaRegistrazione) URL.revokeObjectURL(ultimaRegistrazione);
  ultimaRegistrazione = pezzi.length ? URL.createObjectURL(new Blob(pezzi, { type: pezzi[0].type })) : null;
  return testoRiconosciuto;
}

export function haRegistrazione() {
  return !!ultimaRegistrazione;
}

export function ascoltaRegistrazione() {
  if (!ultimaRegistrazione) return Promise.resolve();
  return new Promise((fine) => {
    const audio = new Audio(ultimaRegistrazione);
    audio.onended = () => fine();
    audio.onerror = () => fine();
    audio.play().catch(() => fine());
  });
}

// ---------- Focus e tastiera ----------

export function focalizza(id) {
  document.getElementById(id)?.focus();
}

export function sfoca() {
  if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
}

let gestore = null;

export function attivaScorciatoie(dotnet) {
  disattivaScorciatoie();
  gestore = (e) => {
    const inCampo = e.target instanceof Element && e.target.closest('input, textarea, select, button');
    if (e.repeat || e.metaKey || e.ctrlKey || e.altKey) return;
    // Nei campi di testo la tastiera serve per scrivere; sui pulsanti spazio e Invio li premono già.
    if (inCampo && !(e.target.closest('button') && /^[1-4aA]$/.test(e.key))) return;
    if (e.key === ' ') e.preventDefault();
    dotnet.invokeMethodAsync('Tasto', e.key);
  };
  document.addEventListener('keydown', gestore);
}

export function disattivaScorciatoie() {
  if (gestore) document.removeEventListener('keydown', gestore);
  gestore = null;
}

// ---------- Appunti ----------

/** Copia il testo negli appunti; restituisce false se il browser non lo permette. */
export async function copia(testo) {
  try {
    await navigator.clipboard.writeText(testo);
    return true;
  } catch {
    return false;
  }
}

// ---------- Riquadri "Come funziona" ----------

/** true la prima volta che si apre una pagina (e da lì in poi false): il riquadro si apre da solo una volta. */
export function primaVisita(chiave) {
  try {
    const k = 'ponte.visto.' + chiave;
    if (localStorage.getItem(k)) return false;
    localStorage.setItem(k, '1');
    return true;
  } catch {
    return false;
  }
}


// ---------- Lettura ----------

/** Il testo selezionato con il mouse dentro un testo da leggere (stringa vuota se non c'è). */
export function selezione() {
  const s = window.getSelection();
  if (!s || s.isCollapsed) return '';
  const nodo = s.anchorNode instanceof Element ? s.anchorNode : s.anchorNode?.parentElement;
  if (!nodo?.closest('.testo-lettura')) return '';
  return s.toString().replace(/\s+/g, ' ').trim().slice(0, 300);
}
