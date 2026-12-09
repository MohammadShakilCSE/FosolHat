import { isHubAgent, useSession } from "../auth/session";
import { FieldDeliveriesPage } from "./FieldDeliveriesPage";
import { FieldHarvestPage } from "./FieldHarvestPage";

/** The first field page: harvest weighing for hub agents, the day's deliveries for drivers. */
export function FieldHomePage() {
  const session = useSession();
  return isHubAgent(session) ? <FieldHarvestPage /> : <FieldDeliveriesPage />;
}
