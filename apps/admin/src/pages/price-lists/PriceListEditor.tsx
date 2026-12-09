import { CheckCircleOutlined, SaveOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Flex, InputNumber, Popconfirm, Space, Switch, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { colors } from "../../theme";

type PriceList = Schema<"PriceListDto">;
type PriceItem = Schema<"PriceItemDto">;
type Product = Schema<"ProductDto">;
type ProductUnit = Schema<"ProductUnit">;

/** The three numbers of one row while they are being typed. null = the box is empty. */
interface PriceInput {
  farmerPrice: number | null;
  buyerPrice: number | null;
  gradeAPremiumPercent: number | null;
}

/** One table row: an active product, or a product already on the list (which may have been deactivated since). */
interface Row {
  productId: string;
  nameEn: string;
  nameBn: string;
  unit: ProductUnit;
  isActive: boolean;
  /** The saved price, or undefined when the product isn't on the list. */
  item: PriceItem | undefined;
}

/**
 * The prices of one price list. A draft is edited row by row: type the prices, then Save (or "Save all").
 * A published list, or one whose cycle is past its cut-off, is read-only.
 */
export function PriceListEditor({ priceList, cycleIsOpen }: { priceList: PriceList; cycleIsOpen: boolean }) {
  const { message } = App.useApp();
  const products = api.useQuery("get", "/admin/products");
  const setItem = api.useMutation("put", "/admin/price-lists/{priceListId}/items/{productId}");
  const removeItem = api.useMutation("delete", "/admin/price-lists/{priceListId}/items/{productId}");
  const publish = api.useMutation("post", "/admin/price-lists/{priceListId}/publish");

  // Prices typed but not saved yet, by product id.
  const [inputs, setInputs] = useState<Record<string, PriceInput>>({});
  const [onlyOnList, setOnlyOnList] = useState(false);
  const [savingAll, setSavingAll] = useState(false);

  const isDraft = priceList.status === "Draft";
  const editable = isDraft && cycleIsOpen;

  const rows = buildRows(priceList.items, products.data ?? [], editable && !onlyOnList);
  const changedRows = rows.filter((row) => isChanged(row, inputs[row.productId]));

  async function reload() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/price-lists/{priceListId}"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/price-lists"] });
  }

  function currentInput(row: Row): PriceInput {
    const typed = inputs[row.productId];
    if (typed !== undefined) {
      return typed;
    }
    if (row.item !== undefined) {
      return {
        farmerPrice: row.item.farmerPrice,
        buyerPrice: row.item.buyerPrice,
        gradeAPremiumPercent: row.item.gradeAPremiumPercent,
      };
    }
    return { farmerPrice: null, buyerPrice: null, gradeAPremiumPercent: null };
  }

  function changeInput(row: Row, field: keyof PriceInput, value: number | null) {
    const updated = { ...currentInput(row), [field]: value };
    setInputs((previous) => ({ ...previous, [row.productId]: updated }));
  }

  function forgetInput(productId: string) {
    setInputs((previous) => {
      const next = { ...previous };
      delete next[productId];
      return next;
    });
  }

  /** Saves one row. Returns false if it could not be saved (the reason is already shown). */
  async function saveRow(row: Row): Promise<boolean> {
    const input = currentInput(row);
    const problem = checkInput(input);
    if (problem !== null) {
      message.warning(`${row.nameEn}: ${problem}`);
      return false;
    }

    try {
      await setItem.mutateAsync({
        params: { path: { priceListId: priceList.id, productId: row.productId } },
        body: {
          farmerPrice: input.farmerPrice!,
          buyerPrice: input.buyerPrice!,
          // An empty premium box means "no premium".
          gradeAPremiumPercent: input.gradeAPremiumPercent ?? 0,
        },
      });
    } catch (error) {
      message.error(`${row.nameEn}: ${getErrorMessage(error)}`);
      return false;
    }

    forgetInput(row.productId);
    return true;
  }

  async function saveOne(row: Row) {
    const saved = await saveRow(row);
    if (saved) {
      message.success(`${row.nameEn} saved`);
    }
    await reload();
  }

  // One request per row, one after the other: the API returns the whole list each time, and a failure
  // stops here so the user sees which product needs fixing.
  async function saveAll() {
    setSavingAll(true);
    let savedCount = 0;
    for (const row of changedRows) {
      const saved = await saveRow(row);
      if (!saved) {
        break;
      }
      savedCount++;
    }
    setSavingAll(false);
    if (savedCount > 0) {
      message.success(`${savedCount} price${savedCount === 1 ? "" : "s"} saved`);
    }
    await reload();
  }

  async function remove(row: Row) {
    try {
      await removeItem.mutateAsync({ params: { path: { priceListId: priceList.id, productId: row.productId } } });
      forgetInput(row.productId);
      message.success(`${row.nameEn} taken off the list`);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reload();
  }

  async function publishList() {
    try {
      await publish.mutateAsync({ params: { path: { priceListId: priceList.id } } });
      message.success("Price list published. Buyers can see these prices now.");
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await reload();
  }

  return (
    <Card>
      <Flex justify="space-between" align="center" wrap gap={12} style={{ marginBottom: 16 }}>
        <Space size="middle" wrap>
          {isDraft ? <Tag color="gold">Draft</Tag> : <Tag color="green">Published</Tag>}
          <Typography.Text type="secondary">
            {priceList.items.length} product{priceList.items.length === 1 ? "" : "s"} on the list
            {priceList.publishedAt ? ` · published ${formatDateTime(priceList.publishedAt)}` : ""}
          </Typography.Text>
          {editable && (
            <Space>
              <Switch size="small" checked={onlyOnList} onChange={setOnlyOnList} />
              <Typography.Text>Only products on the list</Typography.Text>
            </Space>
          )}
        </Space>

        {editable && (
          <Space>
            <Button icon={<SaveOutlined />} disabled={changedRows.length === 0} loading={savingAll} onClick={saveAll}>
              Save all{changedRows.length > 0 ? ` (${changedRows.length})` : ""}
            </Button>
            <Popconfirm
              title="Publish this price list?"
              description="Buyers will see these prices, and they can't be changed afterwards."
              okText="Publish"
              disabled={changedRows.length > 0 || priceList.items.length === 0}
              onConfirm={publishList}
            >
              <Button
                type="primary"
                icon={<CheckCircleOutlined />}
                loading={publish.isPending}
                disabled={changedRows.length > 0 || priceList.items.length === 0}
              >
                Publish
              </Button>
            </Popconfirm>
          </Space>
        )}
      </Flex>

      {isDraft && !cycleIsOpen && (
        <Alert
          type="warning"
          title="This cycle is past its cut-off. The draft can no longer be changed or published."
          style={{ marginBottom: 16 }}
        />
      )}
      {editable && changedRows.length > 0 && (
        <Alert type="info" title="Save your changes before publishing." style={{ marginBottom: 16 }} />
      )}
      {products.error && <Alert type="error" title={getErrorMessage(products.error)} style={{ marginBottom: 16 }} />}

      <Table<Row>
        rowKey="productId"
        size="middle"
        loading={products.isLoading}
        dataSource={rows}
        pagination={false}
        locale={{ emptyText: "No products on this list." }}
        columns={[
          {
            title: "Product",
            render: (_, row) => (
              <div>
                <Typography.Text strong>{row.nameEn}</Typography.Text>{" "}
                {!row.isActive && <Tag>Inactive</Tag>}
                {editable && row.item === undefined && !isChanged(row, inputs[row.productId]) && (
                  <Tag color="default">Not on list</Tag>
                )}
                <div>
                  <Typography.Text type="secondary">{row.nameBn}</Typography.Text>
                </div>
              </div>
            ),
          },
          { title: "Unit", dataIndex: "unit", width: 80 },
          {
            title: "Farmer price",
            width: 150,
            render: (_, row) =>
              editable && row.isActive ? (
                <MoneyInput value={currentInput(row).farmerPrice} onChange={(value) => changeInput(row, "farmerPrice", value)} />
              ) : (
                showTaka(row.item?.farmerPrice)
              ),
          },
          {
            title: "Buyer price",
            width: 150,
            render: (_, row) =>
              editable && row.isActive ? (
                <MoneyInput value={currentInput(row).buyerPrice} onChange={(value) => changeInput(row, "buyerPrice", value)} />
              ) : (
                showTaka(row.item?.buyerPrice)
              ),
          },
          {
            title: "Grade A +%",
            width: 120,
            render: (_, row) =>
              editable && row.isActive ? (
                <InputNumber
                  style={{ width: "100%" }}
                  min={0}
                  max={100}
                  precision={2}
                  controls={false}
                  placeholder="0"
                  value={currentInput(row).gradeAPremiumPercent}
                  onChange={(value) => changeInput(row, "gradeAPremiumPercent", value)}
                />
              ) : row.item !== undefined ? (
                `${row.item.gradeAPremiumPercent}%`
              ) : (
                "–"
              ),
          },
          {
            title: "Margin",
            width: 130,
            render: (_, row) => <Margin input={currentInput(row)} />,
          },
          ...(editable
            ? [
                {
                  title: "",
                  width: 170,
                  render: (_: unknown, row: Row) => (
                    <Space>
                      {row.isActive && (
                        <Button
                          size="small"
                          type={isChanged(row, inputs[row.productId]) ? "primary" : "default"}
                          disabled={!isChanged(row, inputs[row.productId])}
                          onClick={() => saveOne(row)}
                        >
                          Save
                        </Button>
                      )}
                      {isChanged(row, inputs[row.productId]) && (
                        <Button size="small" type="text" onClick={() => forgetInput(row.productId)}>
                          Undo
                        </Button>
                      )}
                      {row.item !== undefined && !isChanged(row, inputs[row.productId]) && (
                        <Popconfirm title={`Take ${row.nameEn} off this list?`} onConfirm={() => remove(row)}>
                          <Button size="small" danger type="text">
                            Remove
                          </Button>
                        </Popconfirm>
                      )}
                    </Space>
                  ),
                },
              ]
            : []),
        ]}
      />
    </Card>
  );
}

/**
 * The rows to show: every product on the list, plus (while editing) every active product that isn't on it yet,
 * so a new product can be priced by typing into its row. Sorted by English name.
 */
function buildRows(items: PriceItem[], products: Product[], includeUnpriced: boolean): Row[] {
  const activeIds = new Set(products.map((p) => p.id));
  const rows: Row[] = items.map((item) => ({
    productId: item.productId,
    nameEn: item.productNameEn,
    nameBn: item.productNameBn,
    unit: item.unit,
    // /admin/products returns active products only, so a product on the list but not in it was deactivated.
    isActive: activeIds.has(item.productId),
    item,
  }));

  if (includeUnpriced) {
    const pricedIds = new Set(items.map((item) => item.productId));
    for (const product of products) {
      if (!pricedIds.has(product.id)) {
        rows.push({
          productId: product.id,
          nameEn: product.nameEn,
          nameBn: product.nameBn,
          unit: product.unit,
          isActive: true,
          item: undefined,
        });
      }
    }
  }

  return rows.sort((a, b) => a.nameEn.localeCompare(b.nameEn));
}

/** True if the user typed something that differs from the saved price. */
function isChanged(row: Row, input: PriceInput | undefined): boolean {
  if (input === undefined) {
    return false;
  }
  if (row.item === undefined) {
    return input.farmerPrice !== null || input.buyerPrice !== null || input.gradeAPremiumPercent !== null;
  }
  return (
    input.farmerPrice !== row.item.farmerPrice ||
    input.buyerPrice !== row.item.buyerPrice ||
    (input.gradeAPremiumPercent ?? 0) !== row.item.gradeAPremiumPercent
  );
}

/** The same rules as the API (PriceList.SetItem), checked first so the user gets a quick, clear message. */
function checkInput(input: PriceInput): string | null {
  if (input.farmerPrice === null || input.buyerPrice === null) {
    return "enter both the farmer price and the buyer price.";
  }
  if (input.farmerPrice <= 0 || input.buyerPrice <= 0) {
    return "prices must be more than 0.";
  }
  if (input.buyerPrice < input.farmerPrice) {
    return "the buyer price can't be lower than the farmer price.";
  }
  return null;
}

function showTaka(value: number | undefined): string {
  return value === undefined ? "–" : formatTaka(value);
}

/** A taka amount box: two decimals, no spinner arrows. */
function MoneyInput({ value, onChange }: { value: number | null; onChange: (value: number | null) => void }) {
  return (
    <InputNumber
      style={{ width: "100%" }}
      prefix="৳"
      min={0}
      precision={2}
      controls={false}
      value={value}
      onChange={onChange}
    />
  );
}

/** What Fosol Hat keeps per unit (buyer − farmer price) and as a share of the buyer price. Red if negative. */
function Margin({ input }: { input: PriceInput }) {
  if (input.farmerPrice === null || input.buyerPrice === null || input.buyerPrice <= 0) {
    return <Typography.Text type="secondary">–</Typography.Text>;
  }
  const margin = input.buyerPrice - input.farmerPrice;
  const percent = Math.round((margin / input.buyerPrice) * 100);
  return (
    <Typography.Text style={{ color: margin < 0 ? colors.danger : colors.textSecondary }}>
      {formatTaka(margin)} ({percent}%)
    </Typography.Text>
  );
}
