"use strict";

// The heading takes the focus, so a screen reader says first that the report was sent. The other button copies its number.
document.querySelector("#sent-title").focus({ preventScroll: true });

const copy = document.querySelector("#copy-btn");
const status = document.querySelector("#copy-status");
copy.addEventListener("click", async () => {
  const label = copy.querySelector("span");
  try {
    await navigator.clipboard.writeText(document.querySelector("#ref-id").textContent.trim());
    label.textContent = "Copied";
    status.textContent = "The report number is copied.";
  } catch {
    status.textContent = "Could not copy. Select the number and copy it.";
  }
  window.setTimeout(() => { label.textContent = "Copy the number"; }, 2000);
});
