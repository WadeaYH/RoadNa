"use strict";

// Volunteer work (replaces donations). Sample data for the preview; nothing is stored or sent.
// The rules, in order:
// 1. A resident becomes available after reading the volunteer policy, agreeing, and signing it with a pen.
//    If the municipality publishes a new version, they read and sign again before volunteering.
// 2. Volunteer ads are posted by a municipality and shown to residents of every city.
//    A resident applies; the municipality that posted the ad accepts or declines.
// 3. A resident can also offer help on their own, for free: resources support (lend a truck, tools,
//    materials) or work support (time and skills). The offer goes to their home municipality, whose
//    manager accepts it (linking it to an ad or a report) or declines it with a reason.
// ASP.NET will keep the signatures, ads, applications and offers.
(() => {
  const CITIES = {
    irbid: { name: "Greater Irbid", code: "IR" }, amman: { name: "Greater Amman", code: "AM" }, zarqa: { name: "Greater Zarqa", code: "ZA" },
    aqaba: { name: "Aqaba", code: "AQ" }, salt: { name: "Greater Salt", code: "SA" }, madaba: { name: "Greater Madaba", code: "MA" },
  };
  const HELP = {
    work: { label: "Work support", short: "Work", desc: "Your time and hands: planting, painting, clean-ups, or a skill such as electrics or masonry." },
    resources: { label: "Resources support", short: "Resources", desc: "Something you lend for free: a truck, tools, materials, or a space." },
  };

  const POLICY = {
    version: 2, updated: "October 2026",
    changes: "Version 2 adds the rules for lending resources and the minimum age.",
    sections: [
      ["Volunteering is free", "Volunteer work is unpaid. You do not receive money, gifts or favours for it, and you never pay to take part. Volunteering does not move your reports up the queue."],
      ["Who can volunteer", "You must be 18 or older, with a RoadNa resident account. Residents aged 16 or 17 can join with a parent or guardian signing too."],
      ["Safety first", "Follow the crew leader on site. Wear the vest and gear the municipality gives you. Never work on an open road without a municipal crew present. If something feels unsafe, stop and tell the crew leader."],
      ["Accident cover", "During a task the municipality accepted, you are covered by its volunteer accident insurance. Work you do on your own is not covered."],
      ["Lending resources", "You keep ownership of anything you lend. The municipality checks it with you before and after, returns it in the same condition, and pays for fuel and for any damage noted at the return check."],
      ["Respect and privacy", "Be courteous to residents and staff. Do not photograph people without their consent. Only the crew leader sees your name and phone number."],
      ["Stopping", "You can stop volunteering at any time from your profile. The municipality can decline an offer or end a volunteer's participation, and will tell you why."],
    ],
  };

  // Ads from every municipality: residents of any city can apply. kind: work | resources
  const ADS = [
    { id: "VA-IR-021", muni: "irbid", kind: "work", title: "Plant 40 olive trees along University St", when: "Sat 14 Nov, 8:00 to 12:00", place: "University St, Al-Nuzha", spots: 24, filled: 17, bring: "Gloves and water. Tools are provided.", status: "open" },
    { id: "VA-IR-019", muni: "irbid", kind: "work", title: "Repaint the crosswalks on Al-Hashemi St", when: "Sat 7 Nov, 7:00 to 11:00", place: "Al-Hashemi St, Downtown", spots: 10, filled: 10, bring: "Old clothes. Paint and vests are provided.", status: "full" },
    { id: "VA-IR-017", muni: "irbid", kind: "resources", title: "Pickup truck for the Bayt Ras clean-up", when: "Fri 20 Nov, 8:00 to 12:00", place: "Bayt Ras", spots: 3, filled: 1, bring: "A pickup with its driver for four hours. Fuel is paid.", status: "open" },
    { id: "VA-AM-044", muni: "amman", kind: "work", title: "Weekend clean-up of the Al-Wehdat stairs", when: "Sat 21 Nov, 9:00 to 13:00", place: "Al-Wehdat", spots: 40, filled: 26, bring: "Gloves. Bags and tools are provided.", status: "open" },
    { id: "VA-AM-041", muni: "amman", kind: "resources", title: "Generators for the Marka night repairs", when: "Nights of 16 to 18 Nov", place: "Marka", spots: 2, filled: 0, bring: "A portable generator of 5 kW or more.", status: "open" },
    { id: "VA-ZA-006", muni: "zarqa", kind: "work", title: "Help paint the Zarqa Camp school wall", when: "Sat 14 Nov, 9:00 to 14:00", place: "Zarqa Camp", spots: 15, filled: 9, bring: "Old clothes. Paint and brushes are provided.", status: "open" },
    { id: "VA-ZA-004", muni: "zarqa", kind: "resources", title: "Shade tents for the New Zarqa market day", when: "Thu 19 Nov, all day", place: "New Zarqa", spots: 6, filled: 2, bring: "A 3 m shade tent, set up with the crew.", status: "open" },
    { id: "VA-AQ-012", muni: "aqaba", kind: "work", title: "Corniche clean-up after the holiday", when: "Fri 13 Nov, 7:00 to 10:00", place: "Corniche Park", spots: 50, filled: 31, bring: "Hat and water. Gloves are provided.", status: "open" },
    { id: "VA-SA-003", muni: "salt", kind: "work", title: "Restore the old stone steps in Old Salt", when: "Three Saturdays from 21 Nov", place: "Hammam St, Old Salt", spots: 8, filled: 3, bring: "Stone masons and helpers. A heritage engineer leads.", status: "open" },
    { id: "VA-MA-002", muni: "madaba", kind: "resources", title: "Lend a water tanker for the park trees", when: "Mornings, 23 to 27 Nov", place: "Archaeological Park", spots: 1, filled: 0, bring: "A water tanker with its driver.", status: "open" },
    { id: "VA-MA-001", muni: "madaba", kind: "work", title: "Fix the benches in the Archaeological Park", when: "Sat 28 Nov, 9:00 to 12:00", place: "Archaeological Park", spots: 6, filled: 2, bring: "Basic carpentry helps. Tools are provided.", status: "open" },
  ];

  // The signed-in resident (Lina Obeidat in the preview). She signed version 1, so version 2 asks her to sign again.
  const ME = {
    name: "Lina Obeidat", city: "irbid", area: "Downtown", signedVersion: 1, signedOn: "Mar 12, 2026", available: true,
    applications: [
      { ad: "VA-IR-019", status: "accepted", note: "Meet the crew at the Al-Hashemi St roundabout at 6:45." },
      { ad: "VA-ZA-006", status: "pending", note: "Greater Zarqa will reply before Thu 12 Nov." },
    ],
    offers: [
      { id: "OF-026", kind: "resources", what: "Folding tables and chairs for community events", when: "Most weekends", status: "accepted", reply: "Used at the Downtown proposal meeting on Oct 30. Thank you." },
    ],
  };

  // Offers residents of this municipality sent on their own (the manager's inbox)
  const OFFERS = [
    { id: "OF-031", from: "Khaled O.", area: "Bayt Ras", kind: "resources", what: "Pickup truck with a driver", when: "Weekends in November", sent: "Today", status: "new" },
    { id: "OF-030", from: "Huda K.", area: "Al-Nuzha", kind: "work", what: "Qualified electrician. Can check street lamp wiring alongside a crew.", when: "Evenings, twice a month", sent: "Yesterday", status: "new" },
    { id: "OF-028", from: "Noor A.", area: "Downtown", kind: "resources", what: "50 bags of cement left over from building work", when: "Can deliver this week", sent: "Nov 3", status: "new" },
    { id: "OF-024", from: "Omar T.", area: "Al-Andalus", kind: "work", what: "Painting, with five friends", when: "Saturdays", sent: "Oct 28", status: "accepted", link: "VA-IR-019" },
    { id: "OF-020", from: "Fadi M.", area: "Al-Manara", kind: "resources", what: "Two aluminium ladders", when: "Any time", sent: "Oct 21", status: "declined", reason: "Ladders used on the street must be certified. Thank you for offering." },
  ];

  // Who applied to this municipality's ads (residents of any city)
  const APPLICANTS = {
    "VA-IR-021": [["Rami N.", "irbid", "Can bring two shovels"], ["Sara K.", "amman", "Visiting family that weekend"], ["Karim S.", "irbid", ""], ["Dana M.", "irbid", "With my son, 17 (guardian signed)"]],
    "VA-IR-019": [["Omar T.", "irbid", "Five friends with me"], ["Lina Obeidat", "irbid", ""]],
    "VA-IR-017": [["Khaled O.", "irbid", "Pickup, free on Friday"], ["Yousef R.", "zarqa", "Small truck, can drive up early"]],
  };
  const POOL = [["Rasha H.", "Weekends only"], ["Ali B.", ""], ["Maha T.", "Can bring tools"], ["Bilal S.", "Experienced"], ["Ruba A.", ""]];
  const applicantsFor = (ad) => APPLICANTS[ad.id] || POOL.slice(0, 2 + (ad.id.charCodeAt(ad.id.length - 1) % 3)).map(([n, note], i) => [n, i === 1 ? "irbid" : ad.muni, note]);

  // Residents of this municipality who are available (signed the policy)
  const VOLUNTEERS = [
    { name: "Lina Obeidat", area: "Downtown", version: 1, help: ["work", "resources"], skills: "Event set-up, folding tables" },
    { name: "Omar T.", area: "Al-Andalus", version: 2, help: ["work"], skills: "Painting" },
    { name: "Huda K.", area: "Al-Nuzha", version: 2, help: ["work"], skills: "Electrician" },
    { name: "Khaled O.", area: "Bayt Ras", version: 2, help: ["resources"], skills: "Pickup truck" },
    { name: "Karim S.", area: "University St", version: 2, help: ["work"], skills: "Planting, first aid" },
    { name: "Dana M.", area: "Al-Manara", version: 1, help: ["work"], skills: "Clean-ups" },
    { name: "Noor A.", area: "Downtown", version: 2, help: ["resources"], skills: "Building materials" },
    { name: "Rami N.", area: "Bayt Ras", version: 2, help: ["work"], skills: "Gardening" },
  ];

  // Help received this year, valued at the crew rate (10 JOD an hour) or the hire price of what was lent
  const DONE = [
    { title: "Bayt Ras school road clean-up", kind: "work", people: 24, hours: 96, value: 960 },
    { title: "Repaint the crosswalks on Al-Hashemi St", kind: "work", people: 10, hours: 40, value: 400 },
    { title: "Olive trees on the Al-Nuzha bus stop strip", kind: "work", people: 18, hours: 72, value: 720 },
    { title: "Pickup trucks lent for the Downtown clean-up", kind: "resources", people: 3, hours: 12, value: 360 },
    { title: "Tables and chairs for the proposal meeting", kind: "resources", people: 1, hours: 0, value: 120 },
  ];
  const totals = () => ({
    people: DONE.reduce((n, d) => n + d.people, 0), hours: DONE.reduce((n, d) => n + d.hours, 0), value: DONE.reduce((n, d) => n + d.value, 0),
    available: VOLUNTEERS.length, resign: VOLUNTEERS.filter((v) => v.version < POLICY.version).length,
    newOffers: OFFERS.filter((o) => o.status === "new").length,
  });

  const ad = (id) => ADS.find((a) => a.id === id);
  const city = (id) => CITIES[id] || { name: id, code: "" };
  window.RoadNaVolunteer = { CITIES, HELP, POLICY, ADS, ME, OFFERS, APPLICANTS, VOLUNTEERS, DONE, applicantsFor, totals, ad, city };
})();
