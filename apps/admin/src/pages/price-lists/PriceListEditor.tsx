import { CheckCircleOutlined, SaveOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Card, Flex, Popconfirm, Space, Switch, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { Margin, MoneyInput, PercentInput } from "./PriceCells";
import { buildRows, checkPrices, isChanged, savedInput, showTaka, type PriceInput, type Row } from "./priceRows";

type PriceList = Schema<"PriceListDto">;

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

  // Prices typed but not saved yet, by product id. A row that isn't in here shows its saved prices.
  const [typedInputs, setTypedInputs] = useState<Record<string, PriceInput>>({});
  const [onlyOnList, setOnlyOnList] = useState(false);
  const [savingAll, setSavingAll] = useState(false);

  const isDraft = priceList.status === "Draft";
  const editable = isDraft && cycleIsOpen;

  const showUnpricedProducts = editable && !onlyOnList;
  const rows = buildRows(priceList.items, products.data ?? [], showUnpricedProducts);
  const changedRows = rows.filter((row) => rowIsChanged(row));
  const canPublish = changedRows.length === 0 && priceList.items.length > 0;

  // ---------- Typed values ----------

  /** What the row's boxes show: what the user typed, or else the saved prices. */
  function currentInput(row: Row): PriceInput {
    const typed = typedInputs[row.productId];
    if (typed !== undefined) {
      return typed;
    }
    return savedInput(row);
  }

  function rowIsChanged(row: Row): boolean {
    return isChanged(row, typedInputs[row.productId]);
  }

  /** Remembers what the user typed in a row (until it is saved or undone). */
  function rememberInput(productId: string, input: PriceInput) {
    setTypedInputs((previous) => {
      const next = { ...previous };
      next[productId] = input;
      return next;
    });
  }

  /** Forgets what the user typed in a row, so it shows the saved prices again. */
  function forgetInput(productId: string) {
    setTypedInputs((previous) => {
      const next = { ...previous };
      delete next[productId];
      return next;
    });
  }

  // ---------- Talking to the API ----------

  async function reload() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/price-lists/{priceListId}"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/price-lists"] });
  }

  /** Saves one row. Returns false if it could not be saved (the reason is already shown). */
  async function saveRow(row: Row): Promise<boolean> {
    const input = currentInput(row);
    const farmerPrice = input.farmerPrice;
    const buyerPrice = input.buyerPrice;

    if (farmerPrice === null || buyerPrice === null) {
      message.warning(`${row.nameEn}: enter both the farmer price and the buyer price.`);
      return false;
    }

    const problem = checkPrices(farmerPrice, buyerPrice);
    if (problem !== null) {
      message.warning(`${row.nameEn}: ${problem}`);
      return false;
    }

    // An empty premium box means "no premium".
    let gradeAPremiumPercent = input.gradeAPremiumPercent;
    if (gradeAPremiumPercent === null) {
      gradeAPremiumPercent = 0;
    }

    try {
      await setItem.mutateAsync({
        params: { path: { priceListId: priceList.id, productId: row.productId } },
        body: { farmerPrice, buyerPrice, gradeAPremiumPercent },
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
    if (savedCount === 1) {
      message.success("1 price saved");
    } else if (savedCount > 1) {
      message.success(`${savedCount} prices saved`);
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

  // ---------- Table cells ----------

  /** A price box while editing; otherwise the saved amount. */
  function renderPrice(row: Row, field: "farmerPrice" | "buyerPrice") {
    if (!editable || !row.isActive) {
      if (row.item === undefined) {
        return showTaka(undefined);
      }
      if (field === "farmerPrice") {
        return showTaka(row.item.farmerPrice);
      }
      return showTaka(row.item.buyerPrice);
    }

    const input = currentInput(row);
    if (field === "farmerPrice") {
      return <MoneyInput value={input.farmerPrice} onChange={(value) => rememberInput(row.productId, { ...input, farmerPrice: value })} />;
    }
    return <MoneyInput value={input.buyerPrice} onChange={(value) => rememberInput(row.productId, { ...input, buyerPrice: value })} />;
  }

  function renderPremium(row: Row) {
    if (editable && row.isActive) {
      const input = currentInput(row);
      return (
        <PercentInput
          value={input.gradeAPremiumPercent}
          onChange={(value) => rememberInput(row.productId, { ...input, gradeAPremiumPercent: value })}
        />
      );
    }

    if (row.item === undefined) {
      return "–";
    }
    return `${row.item.gradeAPremiumPercent}%`;
  }

  function renderProduct(row: Row) {
    const notOnList = editable && row.item === undefined && !rowIsChanged(row);
    return (
      <div>
        <Typography.Text strong>{row.nameEn}</Typography.Text> {!row.isActive && <Tag>Inactive</Tag>}
        {notOnList && <Tag color="default">Not on list</Tag>}
        <div>
          <Typography.Text type="secondary">{row.nameBn}</Typography.Text>
        </div>
      </div>
    );
  }

  /** Save, Undo and Remove. Only shown while editing. */
  function renderActions(row: Row) {
    const changed = rowIsChanged(row);
    return (
      <Space>
        {row.isActive && (
          <Button size="small" type={changed ? "primary" : "default"} disabled={!changed} onClick={() => saveOne(row)}>
            Save
          </Button>
        )}
        {changed && (
          <Button size="small" type="text" onClick={() => forgetInput(row.productId)}>
            Undo
          </Button>
        )}
        {row.item !== undefined && !changed && (
          <Popconfirm title={`Take ${row.nameEn} off this list?`} onConfirm={() => remove(row)}>
            <Button size="small" danger type="text">
              Remove
            </Button>
          </Popconfirm>
        )}
      </Space>
    );
  }

  const columns: TableColumnsType<Row> = [
    { title: "Product", render: (_, row) => renderProduct(row) },
    { title: "Unit", dataIndex: "unit", width: 80 },
    { title: "Farmer price", width: 150, render: (_, row) => renderPrice(row, "farmerPrice") },
    { title: "Buyer price", width: 150, render: (_, row) => renderPrice(row, "buyerPrice") },
    { title: "Grade A +%", width: 120, render: (_, row) => renderPremium(row) },
    { title: "Margin", width: 130, render: (_, row) => <Margin input={currentInput(row)} /> },
  ];
  if (editable) {
    columns.push({ title: "", width: 170, render: (_, row) => renderActions(row) });
  }

  // ---------- Page ----------

  const itemCount = priceList.items.length;
  let summary = itemCount === 1 ? "1 product on the list" : `${itemCount} products on the list`;
  if (priceList.publishedAt) {
    summary += ` · published ${formatDateTime(priceList.publishedAt)}`;
  }

  return (
    <Card>
      <Flex justify="space-between" align="center" wrap gap={12} style={{ marginBottom: 16 }}>
        <Space size="middle" wrap>
          {isDraft ? <Tag color="gold">Draft</Tag> : <Tag color="green">Published</Tag>}
          <Typography.Text type="secondary">{summary}</Typography.Text>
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
              {changedRows.length > 0 ? `Save all (${changedRows.length})` : "Save all"}
            </Button>
            <Popconfirm
              title="Publish this price list?"
              description="Buyers will see these prices, and they can't be changed afterwards."
              okText="Publish"
              disabled={!canPublish}
              onConfirm={publishList}
            >
              <Button type="primary" icon={<CheckCircleOutlined />} loading={publish.isPending} disabled={!canPublish}>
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
        columns={columns}
      />
    </Card>
  );
}
