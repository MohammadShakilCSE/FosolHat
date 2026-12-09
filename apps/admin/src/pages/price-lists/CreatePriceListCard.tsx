import type { Schema } from "@fosolhat/api-client";
import { App, Button, Card, Empty, Flex, Select, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { cycleLabel } from "./cycleLabel";

type Cycle = Schema<"CycleDto">;
type Market = Schema<"Market">;
type PriceListSummary = Schema<"PriceListSummaryDto">;

/**
 * Shown when the chosen cycle has no price list for the chosen market yet.
 * Creates a draft, by default copied from the latest published list of the same market (usually last week's).
 */
export function CreatePriceListCard({
  cycle,
  market,
  canCreate,
  cyclesById,
}: {
  cycle: Cycle;
  market: Market;
  /** False when the cycle is past its cut-off: nothing can be created any more. */
  canCreate: boolean;
  cyclesById: Map<string, Cycle>;
}) {
  const { message } = App.useApp();
  const allPriceLists = api.useQuery("get", "/admin/price-lists");
  const create = api.useMutation("post", "/admin/price-lists");

  // Newest first (the API's order), so the first published list of this market is last week's.
  const copyCandidates = (allPriceLists.data ?? []).filter((list) => list.cycleId !== cycle.id);
  const lastPublished = copyCandidates.find((list) => list.market === market && list.status === "Published");

  // undefined = "not chosen yet": fall back to last week's list. null = the user chose "start empty".
  const [copyFrom, setCopyFrom] = useState<string | null | undefined>(undefined);
  const copyFromId = copyFrom === undefined ? (lastPublished?.id ?? null) : copyFrom;

  function sourceLabel(list: PriceListSummary): string {
    const sourceCycle = cyclesById.get(list.cycleId);
    const cycleName = sourceCycle ? cycleLabel(sourceCycle) : "Older cycle";
    return `${cycleName} · ${list.market} · ${list.status} · ${list.itemCount} products`;
  }

  async function createPriceList() {
    try {
      await create.mutateAsync({ body: { cycleId: cycle.id, market, copyFromPriceListId: copyFromId } });
      message.success("Draft price list created");
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/price-lists"] });
  }

  if (!canCreate) {
    return (
      <Card>
        <Empty description="This cycle has no price list for this market, and it is past its cut-off, so none can be created." />
      </Card>
    );
  }

  return (
    <Card>
      <Empty description={`No ${market} price list for this cycle yet. Buyers see no products until one is published.`}>
        <Flex vertical align="center" gap={12}>
          <Flex align="center" gap={8} wrap justify="center">
            <Typography.Text type="secondary">Start from</Typography.Text>
            <Select
              style={{ width: 460 }}
              loading={allPriceLists.isLoading}
              value={copyFromId ?? "empty"}
              onChange={(value) => setCopyFrom(value === "empty" ? null : value)}
              options={[
                { value: "empty", label: "An empty list" },
                ...copyCandidates.map((list) => ({ value: list.id, label: `Copy: ${sourceLabel(list)}` })),
              ]}
            />
          </Flex>
          <Button type="primary" loading={create.isPending} onClick={createPriceList}>
            Create draft price list
          </Button>
        </Flex>
      </Empty>
    </Card>
  );
}
