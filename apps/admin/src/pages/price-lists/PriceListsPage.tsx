import type { Schema } from "@fosolhat/api-client";
import { Alert, Card, Empty, Flex, Segmented, Select, Space, Spin, Tag, Typography } from "antd";
import { useEffect, useState } from "react";
import { useSearchParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, markets } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { CreatePriceListCard } from "./CreatePriceListCard";
import { cycleLabel, isAcceptingOrders } from "./cycleLabel";
import { PriceListEditor } from "./PriceListEditor";

type Cycle = Schema<"CycleDto">;
type Market = Schema<"Market">;

/**
 * This week's prices: pick a cycle and a market, create the price list (usually a copy of last week's),
 * set every product's farmer and buyer price, then publish.
 * The cycle and market are in the address (?cycleId=…&market=…), so the Cycles and Home pages can link here.
 */
export function PriceListsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");

  // A clock that ticks every 30 seconds, so the screen turns read-only by itself when the cut-off passes.
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(timer);
  }, []);

  const market: Market = searchParams.get("market") === "HubLocal" ? "HubLocal" : "Dhaka";

  // No cycle in the address: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = searchParams.get("cycleId") ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cyclesById = new Map<string, Cycle>((cycles.data ?? []).map((c) => [c.id, c]));
  const cycle = cycleId === undefined ? undefined : cyclesById.get(cycleId);

  const priceLists = api.useQuery(
    "get",
    "/admin/price-lists",
    { params: { query: { cycleId } } },
    { enabled: cycleId !== undefined },
  );
  const summary = priceLists.data?.find((list) => list.market === market);

  const priceList = api.useQuery(
    "get",
    "/admin/price-lists/{priceListId}",
    { params: { path: { priceListId: summary?.id ?? "" } } },
    { enabled: summary !== undefined },
  );

  function choose(nextCycleId: string | undefined, nextMarket: Market) {
    const params: Record<string, string> = { market: nextMarket };
    if (nextCycleId !== undefined) {
      params.cycleId = nextCycleId;
    }
    setSearchParams(params);
  }

  const cycleIsOpen = cycle !== undefined && isAcceptingOrders(cycle, now);
  const loadError = cycles.error ?? priceLists.error ?? priceList.error;

  return (
    <>
      <PageHeader
        title="Price lists"
        description="Each week's prices per market: what the farmer gets and what the buyer pays. Published prices are final."
      />

      <Space style={{ marginBottom: 16 }} wrap size="middle">
        <Select
          style={{ width: 360 }}
          placeholder="Choose a cycle"
          loading={cycles.isLoading}
          value={cycle?.id}
          onChange={(value) => choose(value, market)}
          options={cycles.data?.map((c) => ({
            value: c.id,
            label: (
              <Flex justify="space-between" align="center" gap={8}>
                <span>{cycleLabel(c)}</span>
                <Tag color={cycleStatusColors[c.status]} style={{ marginInlineEnd: 0 }}>
                  {c.status}
                </Tag>
              </Flex>
            ),
          }))}
        />
        <Segmented<Market> options={markets} value={market} onChange={(value) => choose(cycle?.id, value)} />
        {cycle !== undefined && (
          <Typography.Text type="secondary">
            {cycleIsOpen ? `Cut-off ${formatDateTime(cycle.cutoffAt)}` : `Closed for changes (${cycle.status}, cut-off passed)`}
          </Typography.Text>
        )}
      </Space>

      {loadError && <Alert type="error" title={getErrorMessage(loadError)} style={{ marginBottom: 16 }} />}

      {cycles.data?.length === 0 && (
        <Card>
          <Empty description="There are no cycles yet. Create a cycle schedule first; its cycle opens automatically." />
        </Card>
      )}

      {cycle !== undefined && priceLists.isLoading && <Spin />}

      {cycle !== undefined && priceLists.data !== undefined && summary === undefined && (
        <CreatePriceListCard
          key={`${cycle.id}-${market}`}
          cycle={cycle}
          market={market}
          canCreate={cycleIsOpen}
          cyclesById={cyclesById}
        />
      )}

      {summary !== undefined && priceList.isLoading && <Spin />}

      {priceList.data !== undefined && summary !== undefined && priceList.data.id === summary.id && (
        <PriceListEditor key={priceList.data.id} priceList={priceList.data} cycleIsOpen={cycleIsOpen} />
      )}
    </>
  );
}
