"use strict";

// The truck drives to "Today" once, the first time its road is on the screen. Without this file, or with reduced motion, it stands there already.
(() => {
  const truck = document.querySelector(".way__truck");
  if (!truck || !("IntersectionObserver" in window) || matchMedia("(prefers-reduced-motion: reduce), (max-width: 700px)").matches) return;
  new IntersectionObserver((seen, watch) => {
    if (!seen[0].isIntersecting) return;
    watch.disconnect();
    truck.animate([{ translate: "-32vw 0" }, {}], { duration: 1500, easing: "cubic-bezier(.16, .9, .3, 1)" });
  }, { threshold: .6 }).observe(truck.closest(".way"));
})();
