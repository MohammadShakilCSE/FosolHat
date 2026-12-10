import { CameraOutlined, CheckCircleFilled } from "@ant-design/icons";
import { App, Button } from "antd";
import { useRef } from "react";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";

// The same limit as the API (ImageFormat.MaxSizeInBytes), checked here too so a big photo isn't sent at all.
const maxPhotoBytes = 5 * 1024 * 1024;

interface Props {
  allocationId: string;
  harvestLogId: string;
  hasPhoto: boolean;
}

/** Takes (or retakes) a photo of the weighed produce and sends it right away. */
export function HarvestPhotoButton({ allocationId, harvestLogId, hasPhoto }: Props) {
  const { message } = App.useApp();
  const uploadPhoto = api.useMutation("post", "/field/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo");
  const photoInput = useRef<HTMLInputElement>(null);

  async function sendPhoto(file: File) {
    if (file.size > maxPhotoBytes) {
      message.error("The photo must be 5 MB or smaller.");
      return;
    }

    try {
      await uploadPhoto.mutateAsync({
        params: { path: { allocationId, harvestLogId } },
        // The generated type calls a file a "string"; what we really send is the File, inside a FormData.
        body: { photo: file as unknown as string },
        bodySerializer: (body) => {
          const formData = new FormData();
          formData.append("photo", body.photo as unknown as File);
          return formData;
        },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Photo saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/allocations"] });
  }

  return (
    <>
      {/* capture="environment" opens the back camera on phones; on a computer it is a normal file picker. */}
      <input
        ref={photoInput}
        type="file"
        accept="image/jpeg,image/png,image/webp"
        capture="environment"
        style={{ display: "none" }}
        onChange={(event) => {
          const file = event.target.files?.[0];
          // Clear it so choosing the same file again still triggers onChange.
          event.target.value = "";
          if (file !== undefined) {
            void sendPhoto(file);
          }
        }}
      />
      <Button
        size="small"
        icon={hasPhoto ? <CheckCircleFilled style={{ color: "#52c41a" }} /> : <CameraOutlined />}
        loading={uploadPhoto.isPending}
        onClick={() => photoInput.current?.click()}
        aria-label={hasPhoto ? "Retake photo" : "Take photo"}
      >
        {hasPhoto ? "Retake" : "Photo"}
      </Button>
    </>
  );
}
