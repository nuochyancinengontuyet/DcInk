"use strict";

const sheet = document.querySelector("#sheet");
const canvas = document.querySelector("#canvas");
const context = canvas.getContext("2d");
const committedCanvas = document.createElement("canvas");
committedCanvas.width = canvas.width;
committedCanvas.height = canvas.height;
const committedContext = committedCanvas.getContext("2d");

const toolButtons = [...document.querySelectorAll("[data-tool]")];
const swatches = [...document.querySelectorAll("[data-color]")];
const paperButtons = [...document.querySelectorAll("[data-paper-option]")];
const toolName = document.querySelector("#tool-name");
const palette = document.querySelector("#palette");
const colorInput = document.querySelector("#custom-color");
const widthInput = document.querySelector("#width");
const widthLabel = document.querySelector("#width-label");
const undoButton = document.querySelector("#undo-button");
const redoButton = document.querySelector("#redo-button");
const clearButton = document.querySelector("#clear");
const clearDialog = document.querySelector("#clear-dialog");
const status = document.querySelector("#status");
const hint = document.querySelector("#hint");
const storageKey = "dcink.drawing.v1";
const toolWidths = { pen: 5, marker: 24, eraser: 32 };
const paperTypes = ["plain", "dots", "grid"];

let selectedTool = "pen";
let color = "#222621";
let paper = "dots";
let operations = [];
let undone = [];
let active = null;
let renderFrame = 0;
let hasInk = false;

function validStroke(stroke) {
  return stroke && Object.hasOwn(toolWidths, stroke.tool) &&
    /^#[\da-f]{6}$/i.test(stroke.color) &&
    Number.isFinite(stroke.width) && stroke.width >= 1 && stroke.width <= 64 &&
    Array.isArray(stroke.points) && stroke.points.length > 0 &&
    stroke.points.every(point => Array.isArray(point) && point.length === 2 && point.every(Number.isFinite));
}

function showStatus(message, error = false) {
  status.textContent = message;
  status.toggleAttribute("data-error", error);
}

function restore() {
  try {
    const raw = localStorage.getItem(storageKey);
    if (!raw) return;
    const saved = JSON.parse(raw);
    if (!Array.isArray(saved.operations) || !saved.operations.every(op => op?.clear === true || validStroke(op))) {
      throw new Error("Invalid drawing data");
    }
    operations = saved.operations;
    if (paperTypes.includes(saved.paper)) paper = saved.paper;
  } catch {
    showStatus("Không đọc được bản vẽ đã lưu", true);
  }
}

function save() {
  try {
    // A cleared drawing can still be undone in this session.
    const lastClear = operations.findLastIndex(op => op.clear);
    localStorage.setItem(storageKey, JSON.stringify({ paper, operations: operations.slice(lastClear + 1) }));
    showStatus("Đã lưu trên thiết bị");
  } catch {
    showStatus("Chưa lưu được · Có thể xuất PNG", true);
  }
}

function drawStroke(target, stroke) {
  const [start, ...rest] = stroke.points;
  target.save();
  target.globalCompositeOperation = stroke.tool === "eraser" ? "destination-out" : "source-over";
  target.globalAlpha = stroke.tool === "marker" ? .3 : 1;
  target.strokeStyle = stroke.color;
  target.fillStyle = stroke.color;
  target.lineWidth = stroke.width;
  target.lineCap = "round";
  target.lineJoin = "round";
  target.beginPath();

  if (rest.length === 0) {
    target.arc(start[0], start[1], stroke.width / 2, 0, Math.PI * 2);
    target.fill();
  } else {
    target.moveTo(start[0], start[1]);
    for (let i = 0; i < rest.length - 1; i++) {
      const [x, y] = rest[i];
      const [nextX, nextY] = rest[i + 1];
      target.quadraticCurveTo(x, y, (x + nextX) / 2, (y + nextY) / 2);
    }
    target.lineTo(...rest.at(-1));
    target.stroke();
  }
  target.restore();
}

function rebuildDrawing() {
  committedContext.clearRect(0, 0, canvas.width, canvas.height);
  const start = operations.findLastIndex(op => op.clear) + 1;
  hasInk = false;
  for (let i = start; i < operations.length; i++) {
    const stroke = operations[i];
    drawStroke(committedContext, stroke);
    if (stroke.tool !== "eraser") hasInk = true;
  }
}

function render() {
  renderFrame = 0;
  context.clearRect(0, 0, canvas.width, canvas.height);
  context.drawImage(committedCanvas, 0, 0);
  if (active) drawStroke(context, active.stroke);
}

function syncHistory() {
  undoButton.disabled = operations.length === 0 || Boolean(active);
  redoButton.disabled = undone.length === 0 || Boolean(active);
  clearButton.disabled = !hasInk || Boolean(active);
  hint.hidden = hasInk || Boolean(active);
}

function applyPaper() {
  sheet.dataset.paper = paper;
  for (const button of paperButtons) {
    button.setAttribute("aria-pressed", String(button.dataset.paperOption === paper));
  }
}

function setColor(value) {
  color = value;
  colorInput.value = color;
  for (const button of swatches) {
    button.setAttribute("aria-pressed", String(button.dataset.color === color));
  }
}

function selectTool(tool) {
  selectedTool = tool;
  for (const button of toolButtons) {
    const selected = button.dataset.tool === tool;
    button.classList.toggle("active", selected);
    button.setAttribute("aria-pressed", String(selected));
    if (selected) toolName.textContent = button.textContent.trim();
  }
  palette.disabled = tool === "eraser";
  widthInput.value = toolWidths[tool];
  widthLabel.value = toolWidths[tool] + " px";
}

function changeHistory(direction) {
  if (active) return;
  const source = direction === "undo" ? operations : undone;
  const destination = direction === "undo" ? undone : operations;
  if (!source.length) return;
  destination.push(source.pop());
  rebuildDrawing();
  render();
  syncHistory();
  save();
}

function commit(operation) {
  operations.push(operation);
  undone = [];
  if (operation.clear) {
    committedContext.clearRect(0, 0, canvas.width, canvas.height);
    hasInk = false;
  } else {
    drawStroke(committedContext, operation);
    if (operation.tool !== "eraser") hasInk = true;
  }
  render();
  syncHistory();
  save();
}

function addPoint(stroke, event, rect) {
  const x = Math.round((event.clientX - rect.left) * canvas.width / rect.width * 10) / 10;
  const y = Math.round((event.clientY - rect.top) * canvas.height / rect.height * 10) / 10;
  const last = stroke.points.at(-1);
  if (!last || last[0] !== x || last[1] !== y) stroke.points.push([x, y]);
}

canvas.addEventListener("pointerdown", event => {
  if (active || event.button !== 0) return;
  event.preventDefault();
  const stroke = { tool: selectedTool, width: toolWidths[selectedTool], color, points: [] };
  addPoint(stroke, event, canvas.getBoundingClientRect());
  canvas.setPointerCapture(event.pointerId);
  active = { pointerId: event.pointerId, stroke };
  render();
  syncHistory();
});

canvas.addEventListener("pointermove", event => {
  if (active?.pointerId !== event.pointerId) return;
  const rect = canvas.getBoundingClientRect();
  for (const sample of event.getCoalescedEvents?.() || []) {
    addPoint(active.stroke, sample, rect);
  }
  addPoint(active.stroke, event, rect);
  if (!renderFrame) renderFrame = requestAnimationFrame(render);
});

function finishStroke(event) {
  if (active?.pointerId !== event.pointerId) return;
  const { stroke } = active;
  if (event.type === "pointerup") addPoint(stroke, event, canvas.getBoundingClientRect());
  active = null;
  if (renderFrame) cancelAnimationFrame(renderFrame);
  commit(stroke);
}

for (const type of ["pointerup", "pointercancel", "lostpointercapture"]) {
  canvas.addEventListener(type, finishStroke);
}

for (const button of toolButtons) button.addEventListener("click", () => selectTool(button.dataset.tool));
for (const button of swatches) button.addEventListener("click", () => setColor(button.dataset.color));
colorInput.addEventListener("input", () => setColor(colorInput.value));
widthInput.addEventListener("input", () => {
  toolWidths[selectedTool] = Number(widthInput.value);
  widthLabel.value = widthInput.value + " px";
});
for (const button of paperButtons) {
  button.addEventListener("click", () => {
    paper = button.dataset.paperOption;
    applyPaper();
    save();
  });
}

undoButton.addEventListener("click", () => changeHistory("undo"));
redoButton.addEventListener("click", () => changeHistory("redo"));
clearButton.addEventListener("click", () => {
  clearDialog.returnValue = "cancel";
  clearDialog.showModal();
});
clearDialog.addEventListener("close", () => {
  if (clearDialog.returnValue === "clear") commit({ clear: true });
});

document.addEventListener("keydown", event => {
  if (clearDialog.open || event.target instanceof HTMLInputElement || event.altKey) return;
  const key = event.key.toLowerCase();
  if (event.ctrlKey || event.metaKey) {
    if (key === "z" || key === "y") {
      event.preventDefault();
      changeHistory(key === "y" || event.shiftKey ? "redo" : "undo");
    }
    return;
  }
  const shortcuts = { b: "pen", m: "marker", e: "eraser" };
  if (Object.hasOwn(shortcuts, key)) selectTool(shortcuts[key]);
});

document.querySelector("#export").addEventListener("click", () => {
  const image = document.createElement("canvas");
  image.width = canvas.width;
  image.height = canvas.height;
  const target = image.getContext("2d");
  target.fillStyle = "#faf8ef";
  target.fillRect(0, 0, image.width, image.height);
  if (paper === "dots") {
    target.fillStyle = "#a2aa98";
    for (let x = 15; x < image.width; x += 30) {
      for (let y = 15; y < image.height; y += 30) {
        target.beginPath();
        target.arc(x, y, 1, 0, Math.PI * 2);
        target.fill();
      }
    }
  } else if (paper === "grid") {
    target.fillStyle = "#d9ddce";
    for (let x = 0; x < image.width; x += 30) target.fillRect(x, 0, 1, image.height);
    for (let y = 0; y < image.height; y += 30) target.fillRect(0, y, image.width, 1);
  }
  target.drawImage(canvas, 0, 0);
  image.toBlob(blob => {
    if (!blob) {
      showStatus("Không xuất được PNG", true);
      return;
    }
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "DcInk.png";
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1500);
  }, "image/png");
});

restore();
applyPaper();
rebuildDrawing();
render();
syncHistory();
