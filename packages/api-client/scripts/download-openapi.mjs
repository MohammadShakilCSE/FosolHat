// Downloads the API description from the running backend (Development only serves it)
// and saves it as openapi.json. Then "npm run generate" turns it into TypeScript types.
import { writeFile } from "node:fs/promises";

const url = process.env.OPENAPI_URL ?? "http://localhost:5080/openapi/v1.json";

const response = await fetch(url).catch(() => null);
if (response === null || !response.ok) {
  console.error(`Could not download ${url}. Start the API first (dotnet run in backend/src/FosolHat.Api).`);
  process.exit(1);
}

const document = await response.json();
await writeFile(new URL("../openapi.json", import.meta.url), JSON.stringify(document, null, 2) + "\n");
console.log(`Saved openapi.json from ${url}`);