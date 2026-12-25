// Where the sun really stands over a place, from the date, the time and the coordinates.
// Good to a fraction of a degree, which is far more than a drawing needs.
const RAD = Math.PI / 180, DAY = 86400000, TILT = 23.4397 * RAD;

/** alt: degrees above the horizon (below it at night). az: degrees from north, clockwise, so 90 is east and 180 is south. */
export function sunAt(date, lat, lng) {
  const d = date / DAY - 10957.5, m = (357.5291 + 0.98560028 * d) * RAD;
  const l = m + (1.9148 * Math.sin(m) + 0.02 * Math.sin(2 * m) + 0.0003 * Math.sin(3 * m) + 102.9372 + 180) * RAD;
  const dec = Math.asin(Math.sin(TILT) * Math.sin(l)), ra = Math.atan2(Math.sin(l) * Math.cos(TILT), Math.cos(l));
  const h = (280.16 + 360.9856235 * d + lng) * RAD - ra, phi = lat * RAD;
  return {
    alt: Math.asin(Math.sin(phi) * Math.sin(dec) + Math.cos(phi) * Math.cos(dec) * Math.cos(h)) / RAD,
    az: Math.atan2(Math.sin(h), Math.cos(h) * Math.sin(phi) - Math.tan(dec) * Math.cos(phi)) / RAD + 180,
  };
}

/** Sunrise, noon and sunset of the 24 hours that start at the given time, as times in milliseconds. */
export function sunTimes(start, lat, lng) {
  const alt = (t) => sunAt(t, lat, lng).alt + 0.833, STEP = 600000, out = { rise: null, noon: start, set: null };   // the edge of the sun, bent by the air
  let best = -90;
  for (let t = start; t < start + DAY; t += STEP) {
    const a = alt(t), b = alt(t + STEP);
    if (a > best) { best = a; out.noon = t; }
    if ((a < 0) === (b < 0)) continue;
    let lo = t, hi = t + STEP;
    for (let i = 0; i < 12; i++) { const mid = (lo + hi) / 2; if ((alt(mid) < 0) === (a < 0)) lo = mid; else hi = mid; }
    out[a < 0 ? 'rise' : 'set'] = lo;
  }
  return out;
}
