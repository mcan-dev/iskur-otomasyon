type JsQr = typeof import('jsqr').default;

let loading: Promise<JsQr> | null = null;
/** Karekod çözücü yalnızca okutma sırasında yüklenir. Tarayıcıdan bağımsızdır (iPhone ve bilgisayar dahil). */
export const loadDecoder = () => (loading ??= import('jsqr').then((m) => m.default));

const canvas = document.createElement('canvas');

/** Görüntüyü en uzun kenarı `max` olacak şekilde küçültüp içindeki karekodu okur; yoksa null döner. */
export function decode(jsQR: JsQr, source: CanvasImageSource, width: number, height: number, max: number): string | null {
  if (!width || !height) return null;
  const scale = Math.min(1, max / Math.max(width, height));
  canvas.width = Math.round(width * scale);
  canvas.height = Math.round(height * scale);
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return null;
  ctx.drawImage(source, 0, 0, canvas.width, canvas.height);
  const { data } = ctx.getImageData(0, 0, canvas.width, canvas.height);
  return jsQR(data, canvas.width, canvas.height)?.data || null;
}

/** Çekilen fotoğraftaki karekodu okur. Ekran fotoğraflarında desen oluşabildiği için birkaç boyutta denenir. */
export async function decodePhoto(file: File): Promise<string | null> {
  const jsQR = await loadDecoder();
  const url = URL.createObjectURL(file);
  try {
    const img = new Image();
    img.src = url;
    await img.decode();
    for (const max of [1000, 600, 1600, 400]) {
      const found = decode(jsQR, img, img.naturalWidth, img.naturalHeight, max);
      if (found) return found;
    }
    return null;
  } finally {
    URL.revokeObjectURL(url);
  }
}
