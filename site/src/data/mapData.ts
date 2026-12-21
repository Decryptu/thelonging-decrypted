import { type CatalogCheck, WORLD_CATALOG } from "./catalogData";
import atlas from "./cavernAtlas.json";

export type CheckCategory = CatalogCheck["mapCategory"];
export const ROOMS = atlas.rooms;
export const LINKS = atlas.links;
export type Room = (typeof ROOMS)[number];

export const REGION_NAMES: Readonly<Record<string, string>> = {
  shades_home: "The Shade’s Home",
  kings_hall: "The King’s Hall",
  great_cave: "The Great Halls",
  library: "The Library",
  halls_eternity: "Halls of Eternity",
  mushroom_groves: "Great Cave & Mushroom Groves",
  crystal_cavern: "Mines & Sulfur Veins",
  secret_tower: "Secret Tower & Darkness",
  surface_well: "The Well & Surface",
};

const ROOM_NAMES: Readonly<Record<string, string>> = {
  home: "The Shade’s Home",
  king: "The King’s Chamber",
  entrance_hall: "Entrance Hall",
  entrancehall2: "Lower Entrance Hall",
  entrancehall3: "North Entrance Hall",
  treasury: "King’s Treasury",
  entrance_library: "Library Vestibule",
  entrance_labyrinth: "Labyrinth Entrance",
  entrance_eternity: "Entrance to Eternity",
  hall_L_05: "Secret Hall",
  hall_L06_behind: "Behind West Hall 06",
  greatCave_complete: "Great Cave",
  gallery: "Pillared Gallery",
  tower: "Secret Tower",
  exit: "Upper Cavern Exit",
  brunnen: "The Well",
  oberwelt: "Surface",
  mine_01: "Mine Entrance",
  mine_03: "Sulfur Mine",
  mine_04: "Coal Mine",
  mysteryroom_01: "Mystery Room I",
  mysteryroom_02: "Mystery Room II",
  up_01: "Upper Passage",
  up_07: "Upper Exit Gate",
};

export const ROOM_GOALS: Readonly<Record<string, string>> = {
  king: "Wake the Sleeping King",
  home: "Crystal & Book Hunt turn-in",
  oberwelt: "Escape to the surface",
  tower: "Secret Ending",
};

const REQUIREMENT_LABELS: Readonly<Record<string, string>> = {
  mattock_1: "Mattock ×1",
  mattock_2: "Mattock ×2",
  giant_spores: "Giant Mushroom Spores",
  moss_10: "Cavern Moss ×10",
  sulfur: "Sulfur",
  instrument_3: "Musical Instrument Part ×3",
  paper: "Drawing Paper",
};

export const CHECKS_BY_ROOM = new Map<string, CatalogCheck[]>();
for (const check of WORLD_CATALOG.checks) {
  const checks = CHECKS_BY_ROOM.get(check.scene);
  if (checks) checks.push(check);
  else CHECKS_BY_ROOM.set(check.scene, [check]);
}

export function roomName(id: string): string {
  return (
    ROOM_NAMES[id] ??
    id
      .replace(/^hall_R_/i, "east hall ")
      .replace(/^hall[ _]L[ _]/i, "west hall ")
      .replaceAll("_", " ")
      .replace(/\b[a-z]/g, (letter) => letter.toUpperCase())
  );
}

export function formatCheckRequirements(reqs: readonly string[]): string {
  return reqs.map((req) => REQUIREMENT_LABELS[req] ?? req).join(" + ");
}
