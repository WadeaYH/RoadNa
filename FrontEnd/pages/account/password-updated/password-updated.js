"use strict";

// Presentation only: the success badge pops in once. No data is read or stored.
if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
  document.querySelector(".acct-badge--done").animate(
    [{ opacity: 0, transform: "scale(.6)" }, { opacity: 1, transform: "scale(1.1)", offset: 0.65 }, { opacity: 1, transform: "scale(1)" }],
    { duration: 620, easing: "cubic-bezier(0.2, 0.7, 0.2, 1)", delay: 200, fill: "backwards" },
  );
}
