import { DeleteOutlined, UploadOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { App, Avatar, Button, Space, Tooltip, Upload } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Product = Schema<"ProductDto">;

// The same limit as the API (ProductImageFormat.MaxSizeInBytes), checked here too so a big photo isn't sent at all.
const maxPhotoBytes = 5 * 1024 * 1024;

/** The product photo in the products table, with buttons to upload a new one or remove it. */
export function ProductPhoto({ product }: { product: Product }) {
  const { message } = App.useApp();
  const uploadPhoto = api.useMutation("put", "/admin/products/{productId}/image");
  const removePhoto = api.useMutation("delete", "/admin/products/{productId}/image");

  async function upload(file: File) {
    if (file.size > maxPhotoBytes) {
      message.error("The photo must be 5 MB or smaller.");
      return;
    }

    try {
      await uploadPhoto.mutateAsync({
        params: { path: { productId: product.id } },
        // The generated type calls a file a "string"; what we really send is the File, inside a FormData.
        body: { file: file as unknown as string },
        bodySerializer: (body) => {
          const formData = new FormData();
          formData.append("file", body.file as unknown as File);
          return formData;
        },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Photo saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/products"] });
  }

  async function remove() {
    try {
      await removePhoto.mutateAsync({ params: { path: { productId: product.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/products"] });
  }

  return (
    <Space>
      {/* No photo yet: the first letter of the name, like on the website. */}
      <Avatar shape="square" size={48} src={product.imageUrl ?? undefined}>
        {product.nameEn.charAt(0)}
      </Avatar>

      <Upload
        accept="image/jpeg,image/png,image/webp"
        showUploadList={false}
        // Returning false stops Upload from sending the file itself; upload() sends it through the API client.
        beforeUpload={(file) => {
          void upload(file);
          return false;
        }}
      >
        <Tooltip title={product.imageUrl ? "Replace photo" : "Upload photo (JPEG, PNG or WebP, max 5 MB)"}>
          <Button size="small" icon={<UploadOutlined />} loading={uploadPhoto.isPending} />
        </Tooltip>
      </Upload>

      {product.imageUrl && (
        <Tooltip title="Remove photo">
          <Button size="small" icon={<DeleteOutlined />} loading={removePhoto.isPending} onClick={remove} />
        </Tooltip>
      )}
    </Space>
  );
}
