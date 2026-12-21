import { WORLD_CATALOG } from "./data/catalogData";
import {
  CHECKS_BY_ROOM,
  type CheckCategory,
  LINKS,
  REGION_NAMES,
  ROOMS,
  ROOM_GOALS,
  type Room,
  formatCheckRequirements,
  roomName,
} from "./data/mapData";
import { type LiveProgress, RoomTracker } from "./roomTracker";

const STORAGE_KEY = "thelonging_decrypted_tracker_v1";
const SVG_NS = "http://www.w3.org/2000/svg";
const ROOMS_BY_ID = new Map(ROOMS.map((room) => [room.id, room]));

function element<T extends Element>(id: string): T {
  const node = document.getElementById(id);
  if (!node) throw new Error(`Missing map element ${id}`);
  return node as unknown as T;
}

function readManualChecks(): Set<number> {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? "[]");
    if (Array.isArray(saved)) return new Set(saved.filter((id) => Number.isSafeInteger(id)));
  } catch {
    // Storage can be disabled or contain an invalid saved value.
  }
  return new Set();
}

export function initCavernMap(): void {
  const svg = element<SVGSVGElement>("cavern-svg");
  const stage = element("cavern-stage");
  const nodes = element("map-nodes-layer");
  const passages = element("map-passages-layer");
  const selectedLabel = element("atlas-selected-label");
  const roomPaths = element("room-paths");
  const roomPath = element("room-path");
  const roomExits = element("room-exits");
  const picker = element<HTMLSelectElement>("atlas-room-picker");
  const checks = element("region-checks");
  const counts = element("region-depth");
  const heading = element("region-checks-heading");
  const spoilerButton = element("toggle-spoilers-btn");
  const progress = element("atlas-progress");
  const form = element<HTMLFormElement>("room-connect-form");
  const connect = element<HTMLButtonElement>("room-connect");
  const disconnect = element<HTMLButtonElement>("room-disconnect");
  const statusText = element<HTMLElement>("room-status");
  const zoomIn = element<HTMLButtonElement>("atlas-zoom-in");
  const zoomOut = element<HTMLButtonElement>("atlas-zoom-out");
  const filters = document.querySelectorAll<HTMLButtonElement>("[data-filter]");
  const manual = readManualChecks();
  const markers = new Map<string, SVGGElement>();
  const links: { start: string; end: string; line: SVGLineElement }[] = [];
  let live: LiveProgress | undefined;
  let filter: "all" | CheckCategory = "all";
  const home = ROOMS_BY_ID.get("home");
  if (!home) throw new Error("Missing the Shade's Home in the atlas");
  let selected: Room = home;
  let showNames = true;
  let zoom = 1;

  const found = (id: number) => (live?.checked ?? manual).has(id);
  const included = (id: number) => !live || live.available.has(id);
  const roomChecks = (room: Room) =>
    (CHECKS_BY_ROOM.get(room.id) ?? []).filter((c) => included(c.id));

  function renderProgress(): void {
    const tracked = WORLD_CATALOG.checks.filter((check) => included(check.id));
    const total = live?.available.size ?? tracked.length;
    const complete = live?.checked.size ?? tracked.filter((check) => found(check.id)).length;
    const unmapped = total - tracked.length;
    progress.textContent = `${complete}/${total} checked${unmapped ? ` · ${unmapped} unmapped` : ""}`;

    for (const room of ROOMS) {
      const roomLocations = roomChecks(room);
      const done = roomLocations.filter((check) => found(check.id)).length;
      const matches =
        filter === "all" ||
        roomLocations.some((check) => check.mapCategory === filter) ||
        (filter === "endings" && Boolean(ROOM_GOALS[room.id]));
      const marker = markers.get(room.id);
      if (!marker) continue;
      marker.classList.toggle("is-selected", room === selected);
      marker.classList.toggle("is-dimmed", !matches && room !== selected);
      marker.classList.toggle("has-checks", roomLocations.length > 0);
      marker.classList.toggle("is-complete", done > 0 && done === roomLocations.length);
      marker.setAttribute(
        "aria-label",
        `${roomName(room.id)}, ${done} of ${roomLocations.length} checked`,
      );
      marker.setAttribute("aria-pressed", String(room === selected));
    }
    for (const { start, end, line } of links) {
      line.classList.toggle("is-adjacent", start === selected.id || end === selected.id);
    }

    const active = roomChecks(selected);
    counts.textContent = `${REGION_NAMES[selected.region]} · ${active.filter((c) => found(c.id)).length}/${active.length} checked`;
  }

  function renderChecks(): void {
    const visible = roomChecks(selected).filter(
      (check) => filter === "all" || check.mapCategory === filter,
    );
    const goal = (filter === "all" || filter === "endings") && ROOM_GOALS[selected.id];
    heading.textContent = `Checks (${visible.length})`;
    spoilerButton.textContent = showNames ? "Hide check names" : "Show check names";
    checks.replaceChildren();
    if (goal && showNames) {
      const note = document.createElement("li");
      note.textContent = `Goal · ${goal}`;
      checks.append(note);
    }
    if (!visible.length && (!goal || !showNames)) {
      const empty = document.createElement("li");
      empty.textContent = live
        ? "No matching checks in this seed."
        : "No matching checks in this room.";
      checks.append(empty);
    }

    for (const [index, check] of visible.entries()) {
      const row = document.createElement("li");
      row.classList.toggle("is-checked", found(check.id));
      const title = showNames ? check.name : `Check ${index + 1}`;
      const label = document.createElement(live ? "div" : "label");
      label.className = "atlas-check";

      if (live) {
        const state = document.createElement("span");
        state.className = "atlas-check-state";
        state.textContent = found(check.id) ? "Checked" : "Open";
        label.append(state);
      } else {
        const box = document.createElement("input");
        box.type = "checkbox";
        box.checked = found(check.id);
        box.addEventListener("change", () => {
          if (box.checked) manual.add(check.id);
          else manual.delete(check.id);
          try {
            localStorage.setItem(STORAGE_KEY, JSON.stringify([...manual]));
          } catch {
            // The current page can still track checks if storage is disabled.
          }
          row.classList.toggle("is-checked", box.checked);
          renderProgress();
        });
        label.append(box);
      }

      const details = document.createElement("span");
      details.textContent = title;
      const requirement = showNames && formatCheckRequirements(check.requires);
      const reward = showNames && live?.reward(check.id);
      for (const text of [requirement, reward]) {
        if (!text) continue;
        const line = document.createElement("small");
        line.textContent = text;
        details.append(line);
      }
      label.append(details);
      row.append(label);
      checks.append(row);
    }
  }

  function centerRoom(): void {
    const width = svg.clientWidth;
    const height = svg.clientHeight;
    stage.scrollLeft = (width * selected.x) / 900 - stage.clientWidth / 2;
    stage.scrollTop = (height * selected.y) / 600 - stage.clientHeight / 2;
  }

  function selectRoom(room: Room, center = false): void {
    selected = room;
    const name = roomName(room.id);
    element("region-name").textContent = name;
    selectedLabel.textContent = name;
    selectedLabel.setAttribute("x", String(room.x + (room.x >= 450 ? -12 : 12)));
    selectedLabel.setAttribute("y", String(room.y + 4));
    selectedLabel.setAttribute("text-anchor", room.x >= 450 ? "end" : "start");
    picker.value = room.id;
    roomPaths.setAttribute("viewBox", room.viewBox.join(" "));
    roomPaths.setAttribute("aria-label", `Navigable paths in ${name}`);
    roomPath.setAttribute("d", room.path);
    roomExits.replaceChildren();
    for (const id of room.exits) {
      const destination = ROOMS_BY_ID.get(id);
      if (!destination) continue;
      const exit = document.createElement("button");
      exit.type = "button";
      exit.className = "filter-tile";
      exit.textContent = `↗ ${roomName(id)}`;
      exit.addEventListener("click", () => {
        selectRoom(destination, true);
        picker.focus({ preventScroll: true });
      });
      roomExits.append(exit);
    }
    renderProgress();
    renderChecks();
    if (center) centerRoom();
  }

  for (const [id, label] of Object.entries(REGION_NAMES)) {
    const group = document.createElement("optgroup");
    group.label = label;
    const rooms = ROOMS.filter((room) => room.region === id);
    rooms.sort((a, b) => roomName(a.id).localeCompare(roomName(b.id)));
    for (const room of rooms) {
      group.append(new Option(roomName(room.id), room.id));
    }
    picker.append(group);
  }

  for (const [start, end] of LINKS) {
    if (!start || !end) continue;
    const a = ROOMS_BY_ID.get(start);
    const b = ROOMS_BY_ID.get(end);
    if (!a || !b) continue;
    const line = document.createElementNS(SVG_NS, "line");
    line.setAttribute("class", "map-passage");
    line.setAttribute("x1", String(a.x));
    line.setAttribute("y1", String(a.y));
    line.setAttribute("x2", String(b.x));
    line.setAttribute("y2", String(b.y));
    links.push({ start, end, line });
    passages.append(line);
  }

  for (const room of ROOMS) {
    const marker = document.createElementNS(SVG_NS, "g");
    marker.setAttribute("class", "map-node");
    marker.setAttribute("data-region", room.region);
    marker.setAttribute("role", "button");
    marker.setAttribute("tabindex", "0");
    marker.setAttribute("transform", `translate(${room.x} ${room.y})`);

    const pin = document.createElementNS(SVG_NS, "circle");
    pin.setAttribute("r", "8");
    pin.setAttribute("class", "map-node-pin");
    const geometry = document.createElementNS(SVG_NS, "svg");
    geometry.setAttribute("x", "-6");
    geometry.setAttribute("y", "-5");
    geometry.setAttribute("width", "12");
    geometry.setAttribute("height", "10");
    geometry.setAttribute("viewBox", room.viewBox.join(" "));
    geometry.setAttribute("aria-hidden", "true");
    const path = document.createElementNS(SVG_NS, "path");
    path.setAttribute("d", room.path);
    geometry.append(path);
    const title = document.createElementNS(SVG_NS, "title");
    title.textContent = roomName(room.id);
    marker.append(title, pin, geometry);

    marker.addEventListener("click", () => selectRoom(room));
    marker.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === " ") {
        event.preventDefault();
        selectRoom(room);
      }
    });
    markers.set(room.id, marker);
    nodes.append(marker);
  }

  picker.addEventListener("change", () => {
    const room = ROOMS_BY_ID.get(picker.value);
    if (room) selectRoom(room, true);
  });
  spoilerButton.addEventListener("click", () => {
    showNames = !showNames;
    renderChecks();
  });
  for (const button of filters) {
    button.setAttribute("aria-pressed", String(button.dataset.filter === filter));
    button.addEventListener("click", () => {
      filter = (button.dataset.filter ?? "all") as typeof filter;
      for (const other of filters) {
        other.classList.toggle("is-active", other === button);
        other.setAttribute("aria-pressed", String(other === button));
      }
      renderProgress();
      renderChecks();
    });
  }

  function setZoom(level: number): void {
    zoom = Math.min(3, Math.max(1, level));
    svg.style.width = `${zoom * 100}%`;
    zoomIn.disabled = zoom === 3;
    zoomOut.disabled = zoom === 1;
    centerRoom();
  }
  zoomIn.addEventListener("click", () => setZoom(zoom + 0.5));
  zoomOut.addEventListener("click", () => setZoom(zoom - 0.5));

  const tracker = new RoomTracker(
    (state) => {
      live = state;
      renderProgress();
      renderChecks();
    },
    (status, message) => {
      statusText.textContent = message;
      statusText.dataset.status = status;
      const online = status === "connected" || status === "connecting" || status === "retrying";
      connect.disabled = online;
      disconnect.hidden = !online;
    },
  );
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const fields = new FormData(form);
    try {
      tracker.connect(
        String(fields.get("address") ?? ""),
        String(fields.get("slot") ?? ""),
        String(fields.get("password") ?? ""),
      );
      const password = form.elements.namedItem("password");
      if (password instanceof HTMLInputElement) password.value = "";
    } catch (error) {
      statusText.textContent = error instanceof Error ? error.message : "Could not connect.";
      statusText.dataset.status = "error";
    }
  });
  disconnect.addEventListener("click", () => tracker.disconnect());

  setZoom(1);
  selectRoom(selected);
}
