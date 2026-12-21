const DEFAULT_PORT = 38281;
const RETRY_MS = [2000, 5000, 10000, 20000, 30000];
const GAME = "The Longing";
const VERSION = { major: 0, minor: 6, build: 8, class: "Version" };

export function roomUrls(address: string, securePage: boolean): string[] {
  const input = address.trim().replace(/^\/connect\s+/i, "");
  const example = "Enter the room address, for example archipelago.gg:38281.";
  if (!input || /^(?!wss?:)[a-z][a-z\d+.-]*:\/\//i.test(input)) throw new Error(example);
  const explicit = /^wss?:\/\//i.test(input);
  let url: URL;
  try {
    url = new URL(explicit ? input : `ws://${input}`);
  } catch {
    throw new Error(example);
  }
  if (
    !url.hostname ||
    url.username ||
    url.password ||
    url.hash ||
    (!explicit && (url.pathname !== "/" || url.search))
  )
    throw new Error(example);
  const local = /^(localhost|127(?:\.\d{1,3}){3}|\[::1\])$/i.test(url.hostname);
  if (explicit) {
    if (securePage && !local && url.protocol === "ws:") {
      throw new Error("This HTTPS page needs a secure WebSocket (wss://) for remote rooms.");
    }
    return [url.href];
  }
  const port = url.port || (/:0*80\/?$/.test(input) ? 80 : DEFAULT_PORT);
  const host = `${url.hostname}:${port}`;
  return local ? [`ws://${host}/`, `wss://${host}/`] : [`wss://${host}/`];
}

interface Player {
  team: number;
  slot: number;
  alias: string;
  name: string;
}

interface ScoutedItem {
  item: number;
  location: number;
  player: number;
}

type Packet =
  | { cmd: "RoomInfo"; password?: boolean; seed_name?: string }
  | {
      cmd: "Connected";
      team: number;
      slot: number;
      players?: Player[];
      slot_info?: Record<number, { game: string }>;
      checked_locations?: number[];
      missing_locations?: number[];
    }
  | { cmd: "RoomUpdate"; checked_locations?: number[] }
  | { cmd: "LocationInfo"; locations?: ScoutedItem[] }
  | {
      cmd: "DataPackage";
      data?: { games: Record<string, { item_name_to_id: Record<string, number> }> };
    }
  | { cmd: "ConnectionRefused"; errors?: string[] };

export interface LiveProgress {
  available: ReadonlySet<number>;
  checked: ReadonlySet<number>;
  reward(id: number): string | undefined;
}

type Status = "connecting" | "connected" | "retrying" | "closed" | "error";
const REFUSALS: Record<string, string> = {
  InvalidSlot: "No player with that slot name is in this room. Slot names are case-sensitive.",
  InvalidGame: "That slot is for a different game.",
  InvalidPassword: "The room password is incorrect.",
  IncompatibleVersion: "The room refused this tracker’s Archipelago version.",
  InvalidItemsHandling: "The room refused the read-only tracker connection.",
};

export class RoomTracker {
  private socket?: WebSocket;
  private timer?: ReturnType<typeof setTimeout>;
  private ready = false;
  private retry = 0;
  private urls: string[] = [];
  private slotName = "";
  private password = "";
  private uuid = "";
  private seed = "";
  private slot = 0;
  private players = new Map<number, string>();
  private games: Record<number, { game: string }> = {};
  private available = new Set<number>();
  private checked = new Set<number>();
  private scouted = new Map<number, ScoutedItem>();
  private requestedGames = new Set<string>();
  private itemNames = new Map<string, Map<number, string>>();

  constructor(
    private readonly onProgress: (progress: LiveProgress | undefined) => void,
    private readonly onStatus: (status: Status, message: string) => void,
  ) {}

  connect(address: string, slot: string, password: string): void {
    const urls = roomUrls(address, window.location.protocol === "https:");
    const name = slot.trim();
    if (!name) throw new Error("Enter your Archipelago slot name.");
    this.disconnect();
    this.urls = urls;
    this.slotName = name;
    this.password = password;
    this.uuid = Array.from(crypto.getRandomValues(new Uint32Array(4)), (n) => n.toString(16)).join(
      "-",
    );
    this.open(0);
  }

  disconnect(): void {
    this.closeSocket();
    this.ready = false;
    this.retry = 0;
    this.password = "";
    this.onProgress(undefined);
    this.onStatus("closed", "Manual tracking");
  }

  private closeSocket(): void {
    clearTimeout(this.timer);
    const socket = this.socket;
    this.socket = undefined;
    socket?.close();
  }

  private stop(message: string): void {
    this.disconnect();
    this.onStatus("error", message);
  }

  private open(index: number): void {
    const url = this.urls[index];
    if (!url) return;
    this.onStatus("connecting", `Connecting to ${new URL(url).host}…`);
    let socket: WebSocket;
    try {
      socket = new WebSocket(url);
    } catch {
      this.lost(index);
      return;
    }
    this.socket = socket;
    this.timer = setTimeout(() => {
      this.closeSocket();
      this.lost(index);
    }, 12000);
    socket.onclose = () => {
      if (this.socket !== socket) return;
      this.closeSocket();
      this.lost(index);
    };
    socket.onmessage = (event) => {
      let packets: Packet[];
      try {
        packets = JSON.parse(event.data);
      } catch {
        return;
      }
      if (!Array.isArray(packets)) return;
      for (const packet of packets) {
        if (this.socket !== socket) return;
        this.receive(packet);
      }
    };
  }

  private lost(index: number): void {
    if (!this.ready && index + 1 < this.urls.length) {
      this.open(index + 1);
      return;
    }
    if (!this.ready) {
      this.stop(
        "Could not reach the room. Check its address and port and make sure it is running.",
      );
      return;
    }
    const delay = RETRY_MS[this.retry++] ?? 30000;
    this.onStatus("retrying", `Connection lost. Reconnecting in ${delay / 1000}s…`);
    this.timer = setTimeout(() => this.open(index), delay);
  }

  private send(packet: object): void {
    if (this.socket?.readyState === WebSocket.OPEN) {
      this.socket.send(JSON.stringify([packet]));
    }
  }

  private scout(locations: number[]): void {
    if (locations.length) this.send({ cmd: "LocationScouts", locations, create_as_hint: 0 });
  }

  private publish(): void {
    this.onProgress({
      available: this.available,
      checked: this.checked,
      reward: (id) => {
        const entry = this.scouted.get(id);
        if (!entry || !this.checked.has(id)) return;
        const game = this.games[entry.player]?.game;
        const name = game && this.itemNames.get(game)?.get(entry.item);
        if (!name) return;
        const player = this.players.get(entry.player);
        return entry.player !== this.slot && player ? `${name} → ${player}` : name;
      },
    });
  }

  private receive(packet: Packet): void {
    switch (packet?.cmd) {
      case "RoomInfo":
        this.seed = packet.seed_name ?? "";
        if (packet.password && !this.password) {
          this.stop("This room requires a password.");
          return;
        }
        this.send({
          cmd: "Connect",
          game: GAME,
          name: this.slotName,
          password: this.password || null,
          uuid: this.uuid,
          version: VERSION,
          items_handling: 0,
          tags: ["Tracker"],
          slot_data: false,
        });
        break;
      case "Connected": {
        clearTimeout(this.timer);
        this.ready = true;
        this.retry = 0;
        this.slot = packet.slot;
        this.players = new Map(
          (packet.players ?? [])
            .filter((p) => p.team === packet.team)
            .map((p) => [p.slot, p.alias || p.name]),
        );
        this.games = packet.slot_info ?? {};
        this.checked = new Set(packet.checked_locations ?? []);
        this.available = new Set([...(packet.missing_locations ?? []), ...this.checked]);
        this.scouted.clear();
        this.requestedGames.clear();
        this.itemNames.clear();
        const alias = this.players.get(this.slot) ?? this.slotName;
        this.onStatus(
          "connected",
          `Following ${alias} live${this.seed ? ` · Seed ${this.seed}` : ""}`,
        );
        this.publish();
        this.scout([...this.checked]);
        break;
      }
      case "ConnectionRefused":
        this.stop(
          packet.errors?.map((error) => REFUSALS[error] ?? error).join(" ") ||
            "The room refused the connection.",
        );
        break;
      case "RoomUpdate": {
        const fresh = (packet.checked_locations ?? []).filter((id) => !this.checked.has(id));
        if (!fresh.length) break;
        for (const id of fresh) {
          this.checked.add(id);
          this.available.add(id);
        }
        this.publish();
        this.scout(fresh);
        break;
      }
      case "LocationInfo": {
        const needed = new Set<string>();
        for (const entry of packet.locations ?? []) {
          if (!this.checked.has(entry.location)) continue;
          this.scouted.set(entry.location, entry);
          const game = this.games[entry.player]?.game;
          if (game && !this.requestedGames.has(game)) {
            this.requestedGames.add(game);
            needed.add(game);
          }
        }
        if (needed.size) this.send({ cmd: "GetDataPackage", games: [...needed] });
        this.publish();
        break;
      }
      case "DataPackage":
        for (const [game, data] of Object.entries(packet.data?.games ?? {})) {
          this.itemNames.set(
            game,
            new Map(Object.entries(data.item_name_to_id).map(([name, id]) => [id, name])),
          );
        }
        this.publish();
        break;
    }
  }
}
