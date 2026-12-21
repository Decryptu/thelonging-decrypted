"""Build the website atlas from scene transitions and in-game waypoint paths."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import networkx as nx

from extract_catalog import DEFAULT_GAME_DIR, ROOT, extract_catalog

OUTPUT = ROOT / "site" / "src" / "data" / "cavernAtlas.json"

# Game scenes have independent origins. Anchor the schematic overview while
# letting the transition graph arrange the rooms between these landmarks.
LANDMARKS = {
    "king": (0.50, 0.88),
    "home": (0.66, 0.94),
    "library": (0.12, 0.37),
    "halls_of_eternity": (0.06, 0.77),
    "moss_cliff": (0.88, 0.69),
    "mine_04": (0.94, 0.18),
    "tower": (0.45, 0.04),
    "oberwelt": (0.66, 0.04),
}


def project_room(waypoints: list[dict]) -> tuple[str, list[float]]:
    points = [(p["pos"]["x"], -p["pos"]["y"]) for p in waypoints]
    left = min(x for x, _ in points)
    top = min(y for _, y in points)
    width = max(x for x, _ in points) - left
    height = max(y for _, y in points) - top
    scale = 200 / max(width, height, 1)
    padding = 8
    projected = [
        f"{(x - left) * scale + padding:.1f} {(y - top) * scale + padding:.1f}"
        for x, y in points
    ]
    edges = {
        tuple(sorted((i, j)))
        for i, waypoint in enumerate(waypoints)
        for j in waypoint["nextIDs"]
        if 0 <= j < len(points) and i != j
    }
    if not edges:
        raise ValueError("No navigation links found for room")
    path = "".join(f"M{projected[i]}L{projected[j]}" for i, j in sorted(edges))
    return path, [0, 0, round(width * scale + 2 * padding, 2), round(height * scale + 2 * padding, 2)]


def build_atlas(catalog: dict, waypoints: dict[str, list[dict]]) -> dict:
    rooms = [room for room in catalog["rooms"] if room["kind"] == "playable"]
    names = {room["name"] for room in rooms}
    graph = nx.Graph()
    graph.add_nodes_from(room["name"] for room in rooms)
    for room in rooms:
        for transition in room["transitions"]:
            destination = transition["to"]
            if destination in names and destination != room["name"]:
                graph.add_edge(room["name"], destination)

    layout = nx.spring_layout(
        graph, seed=8, pos=LANDMARKS, fixed=list(LANDMARKS), k=0.11, iterations=400
    )
    min_x, min_y = map(min, zip(*layout.values()))
    max_x, max_y = map(max, zip(*layout.values()))
    result = []
    for room in rooms:
        name = room["name"]
        x, y = layout[name]
        try:
            path, view_box = project_room(waypoints[name])
        except (KeyError, ValueError) as error:
            raise ValueError(f"{name}: {error}") from error
        result.append({
            "id": name,
            "region": room["region"],
            "x": round(26 + (x - min_x) / (max_x - min_x) * 848, 1),
            "y": round(22 + (y - min_y) / (max_y - min_y) * 556, 1),
            "exits": sorted({
                t["to"] for t in room["transitions"]
                if t["to"] in names and t["to"] != name
            }),
            "path": path,
            "viewBox": view_box,
        })
    return {"rooms": result, "links": list(graph.edges())}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game-dir", type=Path, default=DEFAULT_GAME_DIR)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    waypoints: dict[str, list[dict]] = {}
    catalog = extract_catalog(args.game_dir, waypoints)
    atlas = build_atlas(catalog, waypoints)
    args.output.write_text(json.dumps(atlas, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Wrote {len(atlas['rooms'])} rooms and {len(atlas['links'])} connections to {args.output}")


if __name__ == "__main__":
    main()
