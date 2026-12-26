"use strict";

// An unfinished form, kept in this browser until it is sent: RoadNa.draft("offer-7") answers { load(), save(value), clear() }.
// The value can hold pictures. It is thrown away after 14 days. In a browser that keeps nothing, the form simply starts empty.
window.RoadNa.draft = (name) => {
  const KEEP = 14 * 86400000;
  const store = (mode, work) => new Promise((resolve) => {
    let opening;
    try { opening = indexedDB.open("roadna-drafts", 1); } catch { resolve(null); return; }
    opening.onupgradeneeded = () => opening.result.createObjectStore("drafts");
    opening.onerror = () => resolve(null);
    opening.onsuccess = () => {
      const base = opening.result;
      let request;
      try {
        const change = base.transaction("drafts", mode);
        request = work(change.objectStore("drafts"));
        change.oncomplete = () => { base.close(); resolve(request.result ?? null); };
        change.onabort = change.onerror = () => { base.close(); resolve(null); };
      } catch { base.close(); resolve(null); }
    };
  });
  return {
    load: async () => { const kept = await store("readonly", (s) => s.get(name)); return kept && Date.now() - kept.at < KEEP ? kept.value : null; },
    save: (value) => store("readwrite", (s) => s.put({ at: Date.now(), value }, name)),
    clear: () => store("readwrite", (s) => s.delete(name)),
  };
};
