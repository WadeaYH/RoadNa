"use strict";

// Asks the phone for its place once, after a press, and sends it to the server. Used by the city menu, sign up and the resident's profile.
// The numbers are rounded to about 100 metres, sent with POST, and kept nowhere, not here and not on the server.
// RoadNa.findPlace(url) answers what the server says, or { ok: false, error } in words that can be shown.
window.RoadNa.findPlace = async (url, otherwise = "Choose your city from the list.") => {
  const at = await new Promise((resolve) => {
    if (!navigator.geolocation) { resolve(null); return; }
    navigator.geolocation.getCurrentPosition((place) => resolve(place.coords), () => resolve(null), { enableHighAccuracy: false, maximumAge: 0, timeout: 10000 });
  });
  if (!at) return { ok: false, error: `We could not get your place. ${otherwise}` };
  return window.RoadNa.post(url, { lat: at.latitude.toFixed(3), lng: at.longitude.toFixed(3), accuracyMeters: Math.round(at.accuracy) }, { quiet: true });
};
