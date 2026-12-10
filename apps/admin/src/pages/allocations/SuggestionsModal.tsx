import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Checkbox, Empty, Flex, InputNumber, Modal, Spin, Table, Typography } from "antd";
import { useState } from "react";
import { api, fetchClient, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Suggestion = Schema<"AllocationSuggestionDto">;
type SuggestedFarmer = Schema<"SuggestedFarmerDto">;

interface Props {
  cycleId: string;
  /** Only suggest this hub's farmers; undefined = every hub. */
  hubId: string | undefined;
  onClose: () => void;
}

// One suggested farmer for one product.
function keyOf(suggestion: Suggestion, farmer: SuggestedFarmer): string {
  return `${suggestion.productId}:${farmer.farmerId}`;
}

/**
 * Suggested allocations for what buyers ordered but nobody is planned to bring yet, from the farmers' crops.
 * Ops untick or change quantities, then plan the rest in one go.
 */
export function SuggestionsModal({ cycleId, hubId, onClose }: Props) {
  const { message } = App.useApp();
  const suggestions = api.useQuery("get", "/admin/allocations/suggestions", { params: { query: { cycleId, hubId } } });
  // Every suggestion starts ticked with the suggested quantity; these hold only what ops changed.
  const [unticked, setUnticked] = useState<Set<string>>(new Set());
  const [quantities, setQuantities] = useState<Record<string, number>>({});
  const [saving, setSaving] = useState(false);

  const list = suggestions.data ?? [];
  const chosen: { suggestion: Suggestion; farmer: SuggestedFarmer; quantity: number }[] = [];
  for (const suggestion of list) {
    for (const farmer of suggestion.farmers) {
      const key = keyOf(suggestion, farmer);
      if (!unticked.has(key)) {
        chosen.push({ suggestion, farmer, quantity: quantities[key] ?? farmer.suggestedQuantity });
      }
    }
  }

  function setTicked(key: string, ticked: boolean) {
    const next = new Set(unticked);
    if (ticked) {
      next.delete(key);
    } else {
      next.add(key);
    }
    setUnticked(next);
  }

  async function planChosen() {
    setSaving(true);
    let planned = 0;
    const failures: string[] = [];

    // One request per allocation: if one fails (e.g. the price list changed), the others are still planned.
    for (const item of chosen) {
      try {
        const { error } = await fetchClient.POST("/admin/allocations", {
          body: { cycleId, farmerId: item.farmer.farmerId, productId: item.suggestion.productId, quantity: item.quantity },
        });
        if (error === undefined) {
          planned++;
        } else {
          failures.push(`${item.farmer.farmerName}, ${item.suggestion.productNameEn}: ${getErrorMessage(error)}`);
        }
      } catch (error) {
        failures.push(`${item.farmer.farmerName}, ${item.suggestion.productNameEn}: ${getErrorMessage(error)}`);
      }
    }

    setSaving(false);
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/allocations"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/allocations/suggestions"] });

    if (failures.length === 0) {
      message.success(`${planned} ${planned === 1 ? "allocation" : "allocations"} planned`);
      onClose();
    } else {
      message.error({ content: `Not planned: ${failures.join("; ")}`, duration: 10 });
    }
  }

  return (
    <Modal
      open
      title="Suggested allocations"
      width={760}
      okText={`Plan ${chosen.length} ${chosen.length === 1 ? "allocation" : "allocations"}`}
      okButtonProps={{ disabled: chosen.length === 0 }}
      confirmLoading={saving}
      onOk={planChosen}
      onCancel={onClose}
      destroyOnHidden
    >
      <Typography.Paragraph type="secondary">
        Products buyers ordered more of than is planned, with farmers who grow them (biggest weekly amount first).
        {hubId !== undefined && " Only this hub's farmers are suggested."}
      </Typography.Paragraph>

      {suggestions.isLoading && <Spin />}
      {suggestions.error && <Alert type="error" title={getErrorMessage(suggestions.error)} />}
      {suggestions.data?.length === 0 && <Empty description="Everything ordered is planned." />}

      <Flex vertical gap={16}>
        {list.map((suggestion) => (
          <div key={suggestion.productId} className="suggestion">
            <Flex justify="space-between" wrap gap={8}>
              <Typography.Text strong>
                {suggestion.productNameEn} · {suggestion.productNameBn}
              </Typography.Text>
              <Typography.Text type="danger">
                Short {suggestion.shortfall} {suggestion.unit} (ordered {suggestion.ordered}, planned {suggestion.planned})
              </Typography.Text>
            </Flex>

            {suggestion.farmers.length === 0 ? (
              <Typography.Text type="secondary">
                No farmer without an allocation grows it. Add crops on the Farmers page.
              </Typography.Text>
            ) : (
              <Table<SuggestedFarmer>
                rowKey="farmerId"
                size="small"
                pagination={false}
                dataSource={suggestion.farmers}
                columns={[
                  {
                    title: "",
                    width: 40,
                    render: (_, farmer) => (
                      <Checkbox
                        checked={!unticked.has(keyOf(suggestion, farmer))}
                        onChange={(event) => setTicked(keyOf(suggestion, farmer), event.target.checked)}
                        aria-label={`Plan ${farmer.farmerName}`}
                      />
                    ),
                  },
                  { title: "Farmer", dataIndex: "farmerName" },
                  { title: "Hub", dataIndex: "hubName" },
                  {
                    title: "Usually brings",
                    align: "right",
                    render: (_, farmer) =>
                      farmer.weeklyQuantity === null ? "-" : `${farmer.weeklyQuantity} ${suggestion.unit} / week`,
                  },
                  {
                    title: `Ask for (${suggestion.unit})`,
                    align: "right",
                    width: 140,
                    render: (_, farmer) => (
                      <InputNumber
                        size="small"
                        min={0.001}
                        max={100000}
                        precision={suggestion.unit !== "Kg" ? 0 : undefined}
                        value={quantities[keyOf(suggestion, farmer)] ?? farmer.suggestedQuantity}
                        onChange={(value) => {
                          if (value !== null) {
                            setQuantities({ ...quantities, [keyOf(suggestion, farmer)]: value });
                          }
                        }}
                      />
                    ),
                  },
                ]}
              />
            )}
          </div>
        ))}
      </Flex>
    </Modal>
  );
}
