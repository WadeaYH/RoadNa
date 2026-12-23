"use strict";

// Home (resident). The page is drawn by the server; this only settles the progress steps in once on load.
if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
  document.querySelectorAll(".steps3 li").forEach((step, index) => {
    step.animate([{ opacity: 0, transform: "translateY(6px)" }, { opacity: 1, transform: "none" }], {
      duration: 420, delay: 120 + (index % 4) * 70, easing: "cubic-bezier(0.2, 0.7, 0.2, 1)", fill: "backwards",
    });
  });
}
