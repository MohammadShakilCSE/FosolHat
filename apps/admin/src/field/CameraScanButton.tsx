import { CameraOutlined } from "@ant-design/icons";
import { Alert, Button, Modal, Tag, Typography } from "antd";
import QrScanner from "qr-scanner";
import { useEffect, useRef, useState } from "react";

// The camera sees the same sticker many times a second: the same code is ignored for this long after a scan.
const SameCodePauseMs = 3000;

type ScanOutcome = { code: string; ok: boolean };

/**
 * "Scan with camera": opens the phone's back camera and reads crate QR stickers one after another.
 * Every new code is passed to `onScan`, which returns whether the API accepted it (shown as a green or red tag).
 * The camera stays open for the next crate until the agent presses "Done".
 * Phones only allow the camera on https (or localhost while developing).
 */
export function CameraScanButton({
  onScan,
  disabled = false,
}: {
  onScan: (code: string) => Promise<boolean>;
  disabled?: boolean;
}) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <Button size="large" block icon={<CameraOutlined />} disabled={disabled} onClick={() => setOpen(true)}>
        Scan with camera
      </Button>
      <Modal
        title="Scan crate stickers"
        open={open}
        onCancel={() => setOpen(false)}
        footer={
          <Button type="primary" size="large" block onClick={() => setOpen(false)}>
            Done
          </Button>
        }
        // Unmounting the content when closed turns the camera off.
        destroyOnHidden
        centered
      >
        {open && <CameraView onScan={onScan} />}
      </Modal>
    </>
  );
}

function CameraView({ onScan }: { onScan: (code: string) => Promise<boolean> }) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const onScanRef = useRef(onScan);
  const lastCodeRef = useRef({ code: "", at: 0 });
  const [cameraError, setCameraError] = useState<string | null>(null);
  const [outcomes, setOutcomes] = useState<ScanOutcome[]>([]);

  // The scanner is created once; it always calls the newest onScan through this ref.
  useEffect(() => {
    onScanRef.current = onScan;
  }, [onScan]);

  useEffect(() => {
    const video = videoRef.current;
    if (video === null) {
      return;
    }

    async function handleCode(text: string) {
      const code = text.trim();
      const now = Date.now();
      if (code === "" || (code === lastCodeRef.current.code && now - lastCodeRef.current.at < SameCodePauseMs)) {
        return;
      }
      lastCodeRef.current = { code, at: now };

      // A short buzz tells the agent the sticker was read, without looking at the screen.
      navigator.vibrate?.(80);
      const ok = await onScanRef.current(code);
      setOutcomes((previous) => [{ code: code.toUpperCase(), ok }, ...previous].slice(0, 6));
    }

    const scanner = new QrScanner(video, (result) => void handleCode(result.data), {
      preferredCamera: "environment",
      highlightScanRegion: true,
      returnDetailedScanResult: true,
    });

    scanner.start().catch(() => {
      setCameraError("The camera could not be opened. Allow camera access for this site, or type the code instead.");
    });

    return () => {
      scanner.destroy();
    };
  }, []);

  if (cameraError !== null) {
    return <Alert type="warning" title={cameraError} />;
  }

  return (
    <>
      {/* The scanner draws the frame corners next to the video, positioned against this wrapper. */}
      <div style={{ position: "relative", lineHeight: 0 }}>
        {/* A fixed 4:3 box so the dialog doesn't jump while the camera starts; "cover" fills it with the picture. */}
        <video
          ref={videoRef}
          muted
          playsInline
          style={{ width: "100%", aspectRatio: "4 / 3", objectFit: "cover", borderRadius: 8, background: "#000" }}
        />
      </div>
      <Typography.Paragraph type="secondary" style={{ margin: "8px 0" }}>
        Hold the sticker in the frame. Each crate is added as soon as it is read.
      </Typography.Paragraph>
      {outcomes.map((outcome, index) => (
        <Tag key={`${outcome.code}-${index}`} color={outcome.ok ? "green" : "red"} style={{ marginBottom: 4 }}>
          {outcome.code}
        </Tag>
      ))}
    </>
  );
}
