// RoadNa JO landing: boots the directed city story. Presentation only; ASP.NET will own data.
const story = document.getElementById('story');
const status = document.getElementById('story-status');
status.hidden = false; // shown only when scripts run; without them the noscript note explains instead

function webglAvailable() {
  try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch { return false; }
}
function fallback(message) {
  story.classList.remove('is-ready', 'is-scrolly');
  status.textContent = message;
}

if (!webglAvailable()) fallback('The animated city is not available on this device. The full story and every destination are below.');
else {
  import('./landing/city/story.js')
    .then(({ mountStory }) => mountStory())
    .catch((error) => { console.warn('Story fallback:', error); fallback('The animated city could not start. The full story and every destination are below.'); });
}

// Without the 3D story, the "How RoadNa works" destination still opens its explanation.
document.querySelectorAll('[data-info]').forEach((link) => link.addEventListener('click', (event) => {
  if (story.classList.contains('is-ready')) return;
  event.preventDefault();
  document.getElementById('city-info').showModal();
}));

// Scroll progress bar under the header: fills as the page is read.
const progress = document.getElementById('scroll-progress');
let progressFrame = 0;
const updateProgress = () => {
  progressFrame = 0;
  const max = document.documentElement.scrollHeight - window.innerHeight;
  progress.style.setProperty('--scroll', max > 0 ? Math.min(1, window.scrollY / max).toFixed(4) : '0');
};
window.addEventListener('scroll', () => { if (!progressFrame) progressFrame = requestAnimationFrame(updateProgress); }, { passive: true });
window.addEventListener('resize', updateProgress);
updateProgress();

// ---- Landing extras: counters, before/after slider, community vote, scroll guide ----
{
// Landing page extras: count-up numbers, before/after slider, the city's community vote, scroll guide.
// A resident's vote is saved through /resident/community/vote; guests and staff only see the question.
const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

// Count-up numbers start when they scroll into view.
const format = (value, decimals) => value.toLocaleString('en', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
const countUp = (el) => {
  const target = Number(el.dataset.count);
  const decimals = Number(el.dataset.decimals || 0);
  if (reduceMotion) { el.textContent = format(target, decimals); return; }
  const start = performance.now();
  const duration = 1400;
  const tick = (now) => {
    const t = Math.min(1, Math.max(0, (now - start) / duration));
    el.textContent = format(target * (1 - Math.pow(1 - t, 3)), decimals);
    if (t < 1) requestAnimationFrame(tick);
  };
  requestAnimationFrame(tick);
};
const counters = document.querySelectorAll('[data-count]');
if ('IntersectionObserver' in window) {
  const seen = new IntersectionObserver((entries) => entries.forEach((entry) => {
    if (!entry.isIntersecting) return;
    seen.unobserve(entry.target);
    countUp(entry.target);
  }), { threshold: 0.6 });
  counters.forEach((el) => { el.textContent = format(0, Number(el.dataset.decimals || 0)); seen.observe(el); });
}

// Before / after slider. The range input is the accessible control; dragging anywhere works.
const ba = document.getElementById('ba');
const range = document.getElementById('ba-range');
if (ba && range) {
  range.addEventListener('input', () => { ba.dataset.touched = '1'; ba.style.setProperty('--pos', `${range.value}%`); });
  if (!reduceMotion && 'IntersectionObserver' in window) {
    // A gentle sweep the first time it is seen, so the control is obvious.
    const sweep = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return;
      sweep.disconnect();
      const start = performance.now();
      const step = (now) => {
        const t = Math.min(1, Math.max(0, (now - start) / 2200));
        const pos = 50 + Math.sin(t * Math.PI * 2) * 28 * (1 - t);
        ba.style.setProperty('--pos', `${pos.toFixed(1)}%`);
        range.value = String(Math.round(pos));
        if (t < 1 && !ba.dataset.touched) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    }, { threshold: 0.7 });
    sweep.observe(ba);
  }
}

// The city's open community question. A signed-in resident's vote is saved for real (the same POST as the
// Community votes page) and can be changed until voting closes. A visitor is asked to create an account or
// log in first; staff are told that only residents vote. data-role comes from the server.
const proposal = document.getElementById('proposal');
if (proposal) {
  const meta = document.getElementById('proposal-meta');
  const button = proposal.querySelector('button[type="submit"]');
  const gate = document.getElementById('proposal-gate');
  const role = proposal.dataset.role;
  proposal.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (!proposal.reportValidity()) return;
    const picked = proposal.querySelector('input[name="vote"]:checked');
    const choice = picked.nextElementSibling.textContent;
    if (role === 'resident') {
      gate.hidden = true;
      button.disabled = true;
      const result = await window.RoadNa.post('/resident/community/vote', { proposalId: proposal.dataset.proposal, optionId: picked.value });
      button.disabled = false;
      if (!result.ok) return;
      button.firstChild.textContent = 'Change my vote';
      meta.textContent = `You voted: ${choice}. You can change it until ${proposal.dataset.end}.`;
      return;
    }
    if (role === 'staff') {
      document.getElementById('gate-title').textContent = 'Only resident accounts vote';
      document.getElementById('gate-text').textContent = 'Votes come from residents, so staff cannot sway the result.';
      document.getElementById('gate-actions').hidden = true;
    } else {
      document.getElementById('gate-text').textContent = `Your choice, "${choice}", is not counted yet. One vote per resident, so every vote belongs to an account.`;
    }
    gate.hidden = false;
  });
}

// Guide pin: appears after the story, comments on the section you are reading, tilts as you scroll.
const guide = document.getElementById('guide');
if (guide) {
  const bubble = document.getElementById('guide-bubble');
  const tips = [
    ['explore', guide.getAttribute('href') === '/resident/create-report' ? 'Ready? Tap to report an issue.' : 'Tap to go back to your home.'],
    ['how-it-works', 'Three steps. That is all it takes.'],
    ['impact', 'These numbers update as streets get fixed.'],
    ['before-after', 'Drag the line to see a fix.'],
    ['recent-fixes', 'Follow any report you like.'],
    ['voices', 'Neighbours decide together.'],
  ].map(([id, text]) => [document.getElementById(id), text]).filter(([el]) => el);
  guide.hidden = false;
  let talkTimer = 0;
  let current = null;
  const say = (text) => {
    bubble.textContent = text;
    guide.classList.add('is-talking');
    window.clearTimeout(talkTimer);
    talkTimer = window.setTimeout(() => guide.classList.remove('is-talking'), 4200);
  };
  const explore = document.getElementById('explore');
  let lastY = window.scrollY;
  let tilt = 0;
  let frame = 0;
  const update = () => {
    frame = 0;
    const y = window.scrollY;
    const mid = window.innerHeight * 0.5;
    const afterStory = explore ? explore.getBoundingClientRect().top < window.innerHeight * 0.8 : true;
    guide.classList.toggle('is-on', afterStory);
    if (afterStory) {
      const active = tips.filter(([el]) => { const r = el.getBoundingClientRect(); return r.top < mid && r.bottom > mid; }).pop();
      if (active && active[0] !== current) { current = active[0]; say(active[1]); }
    }
    if (!reduceMotion) {
      tilt = Math.max(-14, Math.min(14, tilt * 0.6 + (y - lastY) * 0.35));
      guide.style.setProperty('--tilt', `${tilt.toFixed(1)}deg`);
    }
    lastY = y;
    if (Math.abs(tilt) > 0.5) frame = requestAnimationFrame(update);
  };
  window.addEventListener('scroll', () => { if (!frame) frame = requestAnimationFrame(update); }, { passive: true });
  window.addEventListener('resize', update);
  update();
}

}

// ---- Destinations: the sign cards are dealt from one pile the first time the section comes into view ----
{
  const deck = document.getElementById('dest-deck');
  const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (deck && !still && 'IntersectionObserver' in window) {
    const cards = [...deck.children];
    const stack = () => {
      deck.classList.remove('is-stacked');
      const box = deck.getBoundingClientRect();
      const cx = box.left + box.width / 2;
      const cy = box.top + Math.min(box.height, 420) / 2;
      cards.forEach((card, i) => {
        const r = card.getBoundingClientRect();
        card.style.setProperty('--i', i);
        card.style.setProperty('--dx', `${Math.round(cx - (r.left + r.width / 2))}px`);
        card.style.setProperty('--dy', `${Math.round(cy - (r.top + r.height / 2))}px`);
        card.style.setProperty('--r', `${(i % 2 ? 1 : -1) * (3 + i * 1.6)}deg`);
      });
      deck.classList.add('is-stacked');
    };
    stack();
    let dealt = false;
    const onResize = () => { if (!dealt) stack(); };
    window.addEventListener('resize', onResize);
    new IntersectionObserver((entries, observer) => {
      if (!entries.some((e) => e.isIntersecting)) return;
      observer.disconnect();
      dealt = true;
      window.removeEventListener('resize', onResize);
      deck.classList.add('is-dealing');
      requestAnimationFrame(() => requestAnimationFrame(() => deck.classList.remove('is-stacked')));
      setTimeout(() => deck.classList.remove('is-dealing'), 1000 + cards.length * 85 + 200);
    }, { threshold: 0.22 }).observe(deck);
  }
}

// ---- Guest navigation: highlight the section being read and slide an amber lane under it ----
{
  const nav = document.getElementById('site-menu');
  const lane = nav?.querySelector('.site-nav__lane');
  const links = [...(nav?.querySelectorAll('a[data-spy]') || [])];
  if (nav && lane && links.length) {
    let active = null;
    const place = (link) => {
      if (!link) { nav.classList.remove('has-lane'); return; }
      nav.style.setProperty('--x', `${link.offsetLeft}px`);
      nav.style.setProperty('--w', `${link.offsetWidth}px`);
      nav.classList.add('has-lane');
    };
    const setActive = (link) => {
      active = link;
      links.forEach((a) => {
        a.classList.toggle('is-active', a === link);
        if (a === link) a.setAttribute('aria-current', 'location'); else a.removeAttribute('aria-current');
      });
      place(link);
    };
    const visible = new Map();
    const spy = new IntersectionObserver((entries) => {
      entries.forEach((e) => visible.set(e.target.id, e.isIntersecting));
      setActive(links.find((a) => visible.get(a.dataset.spy)) || null);
    }, { rootMargin: '-40% 0px -55% 0px' });
    links.forEach((a) => { const section = document.getElementById(a.dataset.spy); if (section) spy.observe(section); });
    // Hovering a link previews the lane change; leaving returns it to the section in view
    links.forEach((a) => a.addEventListener('pointerenter', () => place(a)));
    nav.addEventListener('pointerleave', () => place(active));
    window.addEventListener('resize', () => place(active));
  }
}
