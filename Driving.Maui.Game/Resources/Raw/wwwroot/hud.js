// The picture the game draws over the town: the status lines, the banners, the small map, and the whole menu. The
// host sends it as a list of shapes in screen pixels (see MauiGameContext.cs):
// ["r",x,y,w,h,"#colour",fill,thickness] a box, ["c",x,y,r,"#colour",fill] a disc, ["l",x1,y1,x2,y2,"#colour",thickness]
// a line, ["t",x,y,"text",pixels,"#colour"] a text from its top left, ["p",[x,y,...],"#colour"] a filled polygon.
export const FONT = 'Consolas, "Cascadia Mono", "Roboto Mono", monospace';

function css(hex) {
  if (hex.length === 9) {
    const a = parseInt(hex.slice(1, 3), 16) / 255;
    return `rgba(${parseInt(hex.slice(3, 5), 16)},${parseInt(hex.slice(5, 7), 16)},${parseInt(hex.slice(7, 9), 16)},${a.toFixed(3)})`;
  }
  return hex;
}

export function drawHud(canvas, shapes, scale) {
  const ctx = canvas.getContext('2d');
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.setTransform(scale, 0, 0, scale, 0, 0);
  ctx.textBaseline = 'top';
  for (const shape of shapes) {
    switch (shape[0]) {
      case 'r': {
        const [, x, y, w, h, colour, fill, thickness] = shape;
        // (a filled box on whole pixels of the screen: boxes side by side, as a menu's gradient, leave no seams between them)
        if (fill) {
          const left = Math.floor(x * scale), top = Math.floor(y * scale);
          ctx.setTransform(1, 0, 0, 1, 0, 0);
          ctx.fillStyle = css(colour);
          ctx.fillRect(left, top, Math.ceil((x + w) * scale) - left, Math.ceil((y + h) * scale) - top);
          ctx.setTransform(scale, 0, 0, scale, 0, 0);
        }
        else { ctx.strokeStyle = css(colour); ctx.lineWidth = thickness || 1; ctx.strokeRect(x + 0.5, y + 0.5, w - 1, h - 1); }
        break;
      }
      case 'c': {
        const [, x, y, r, colour, fill] = shape;
        ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2);
        if (fill) { ctx.fillStyle = css(colour); ctx.fill(); } else { ctx.strokeStyle = css(colour); ctx.lineWidth = 1; ctx.stroke(); }
        break;
      }
      case 'l': {
        const [, x1, y1, x2, y2, colour, thickness] = shape;
        ctx.strokeStyle = css(colour); ctx.lineWidth = thickness || 1; ctx.lineCap = 'round';
        ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
        break;
      }
      case 't': {
        const [, x, y, text, pixels, colour] = shape;
        ctx.font = `${pixels}px ${FONT}`; ctx.fillStyle = css(colour);
        ctx.fillText(text, x, y);
        break;
      }
      case 'p': {
        const [, points, colour] = shape;
        ctx.beginPath();
        for (let k = 0; k < points.length; k += 2) ctx.lineTo(points[k], points[k + 1]);
        ctx.closePath(); ctx.fillStyle = css(colour); ctx.fill();
        break;
      }
    }
  }
}
