import { Flex, Typography } from "antd";
import type { ReactNode } from "react";
import { colors, fonts } from "../theme";

/** The top of every page: a big serif title, one line about the page, and the page's main buttons on the right. */
export function PageHeader({ title, description, extra }: { title: string; description?: string; extra?: ReactNode }) {
  return (
    <Flex justify="space-between" align="flex-end" gap={16} wrap style={{ marginBottom: 24 }}>
      <div>
        <Typography.Title level={2} style={{ margin: 0, fontFamily: fonts.display, color: colors.primaryDark }}>
          {title}
        </Typography.Title>
        {description && (
          <Typography.Text type="secondary" style={{ display: "block", marginTop: 4 }}>
            {description}
          </Typography.Text>
        )}
      </div>
      {extra}
    </Flex>
  );
}
