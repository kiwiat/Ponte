// Sintesi vocale del browser (Web Speech API) e scorciatoie da tastiera.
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

export function parla(testo, lingua, velocita) {
  if (!('speechSynthesis' in window)) return;
  speechSynthesis.cancel();
  const u = new SpeechSynthesisUtterance(testo.replace(/\.\.\./g, '…'));
  u.lang = LOCALI[lingua] || lingua;
  const voce = scegliVoce(lingua);
  if (voce) u.voice = voce;
  u.rate = velocita || 0.9;
  speechSynthesis.speak(u);
}

let gestore = null;

export function attivaScorciatoie(dotnet) {
  disattivaScorciatoie();
  gestore = (e) => {
    const inCampo = e.target instanceof Element && e.target.closest('input, textarea, select');
    if (inCampo || e.repeat || e.metaKey || e.ctrlKey || e.altKey) return;
    if (e.key === ' ') e.preventDefault();
    dotnet.invokeMethodAsync('Tasto', e.key);
  };
  document.addEventListener('keydown', gestore);
}

export function disattivaScorciatoie() {
  if (gestore) document.removeEventListener('keydown', gestore);
  gestore = null;
}
