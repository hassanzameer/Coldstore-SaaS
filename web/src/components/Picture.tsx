import type { ReactNode } from 'react'
import { commodityPicture } from '../lib/commodityPicture'

/** Drawings in web/public/pictures. The phone app carries copies: run `npm run pictures` in mobile/ after a change. */
export type PictureName =
  | 'cold-store' | 'truck-in' | 'truck-out' | 'farmers' | 'phone-sync'
  | 'sack' | 'potato' | 'onion' | 'apple' | 'kinnow' | 'carrot' | 'tomato'

/** A coloured drawing. Always beside words that say the same thing, so it has no alt text of its own. */
export function Picture({ name, className }: { name: PictureName; className?: string }) {
  return <img src={`/pictures/${name}.svg`} alt="" className={className ? `picture ${className}` : 'picture'} />
}

/** Page title with a drawing beside it. */
export function PageTitle({ picture, children }: { picture: PictureName; children: ReactNode }) {
  return (
    <div className="page-title">
      <Picture name={picture} />
      <div>{children}</div>
    </div>
  )
}

/** Commodity name with its crop. */
export function CommodityName({ name, nameUr, children }: { name: string; nameUr?: string | null; children?: ReactNode }) {
  return <span className="commodity"><Picture name={commodityPicture(name, nameUr)} /><span>{children ?? name}</span></span>
}

/** What a table shows when it has no rows. */
export function EmptyRow({ colSpan, picture, children }: { colSpan: number; picture: PictureName; children: ReactNode }) {
  return <tr className="empty-row"><td colSpan={colSpan}><Picture name={picture} /><span className="muted">{children}</span></td></tr>
}

/** Customer's initials in a round badge; the colour stays the same for the same customer. */
export function Avatar({ name, code }: { name: string; code: string }) {
  const tint = [...code].reduce((sum, ch) => sum + ch.charCodeAt(0), 0) % 4
  return <span className={`customer-avatar tint-${tint}`} aria-hidden>{name.trim().split(/\s+/).slice(0, 2).map((w) => [...w][0] ?? '').join('').toUpperCase()}</span>
}
