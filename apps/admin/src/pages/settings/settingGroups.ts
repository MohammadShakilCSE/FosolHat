import type { Schema } from "@fosolhat/api-client";

type Setting = Schema<"SettingDto">;

export interface SettingGroup {
  /** The first part of the key: "identity" for "identity.otp.enabled". */
  area: string;
  title: string;
  settings: Setting[];
}

// Titles for the business areas that have settings. An area missing here still shows, under its key.
const areaTitles: Record<string, string> = {
  identity: "Login (SMS codes)",
  cycles: "Cycles",
  ordering: "Ordering",
  fulfillment: "Deliveries",
  notifications: "Notifications",
  money: "Money",
  supply: "Supply",
};

/**
 * Puts settings in one group per business area, in the order of areaTitles, keeping only those whose
 * key or description contains the search text.
 */
export function groupSettings(settings: Setting[], search: string): SettingGroup[] {
  const text = search.trim().toLowerCase();
  const groups: SettingGroup[] = [];

  for (const setting of settings) {
    const matches =
      text === "" || setting.key.toLowerCase().includes(text) || setting.description.toLowerCase().includes(text);
    if (!matches) {
      continue;
    }

    const area = setting.key.split(".")[0];
    let group = groups.find((g) => g.area === area);
    if (group === undefined) {
      group = { area, title: areaTitles[area] ?? area, settings: [] };
      groups.push(group);
    }
    group.settings.push(setting);
  }

  const knownAreas = Object.keys(areaTitles);
  // Known areas in their listed order; unknown ones after them.
  return groups.sort((a, b) => position(knownAreas, a.area) - position(knownAreas, b.area));
}

function position(knownAreas: string[], area: string): number {
  const index = knownAreas.indexOf(area);
  return index === -1 ? knownAreas.length : index;
}
