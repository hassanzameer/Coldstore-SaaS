import { useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router-dom'
import { api } from '../api/client'
import type { ChamberInventory, Facility } from '../api/types'
import { OccupancyBar } from '../components/OccupancyBar'
import { bags } from '../lib/format'
import { CommodityName, PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

export function InventoryPage() {
  const { t } = useT()
  const [params, setParams] = useSearchParams()
  const facilities = useQuery({ queryKey: ['facilities'], queryFn: () => api<Facility[]>('/api/facilities') })
  const facilityId = params.get('facility') ?? facilities.data?.[0]?.id
  const inventory = useQuery({
    queryKey: ['inventory', facilityId],
    queryFn: () => api<ChamberInventory[]>(`/api/facilities/${facilityId}/inventory`),
    enabled: !!facilityId,
  })

  return (
    <section>
      <header className="page-header row">
        <PageTitle picture="sack">
          <h1>{t('Inventory by chamber')}</h1>
          <p className="muted">{t("Each customer's lots and bags currently in each chamber.")}</p>
        </PageTitle>
        <label className="inline">
          {t('Facility')}
          <select value={facilityId ?? ''} onChange={(e) => setParams({ facility: e.target.value })}>
            {facilities.data?.map((f) => <option key={f.id} value={f.id}>{f.name}</option>)}
          </select>
        </label>
      </header>
      {inventory.isError && <p role="alert" className="error">{inventory.error.message}</p>}
      <div className="stack">
        {inventory.data?.map((c) => (
          <article key={c.chamberId} className="card">
            <div className="card-head">
              <div>
                <h2>{c.code} · {c.name}</h2>
                <p className="muted">{bags(c.occupiedBags)}{c.capacityBags ? ` of ${bags(c.capacityBags)}` : ''} bags · {c.lots.length} {c.lots.length === 1 ? 'lot' : 'lots'}</p>
              </div>
            </div>
            <OccupancyBar percent={c.percent} label={`${c.code} occupancy`} />
            {c.lots.length === 0 ? (
              <p className="muted" style={{ marginTop: 12 }}>{t('Empty.')}</p>
            ) : (
              <table>
                <thead>
                  <tr><th>{t('Lot')}</th><th>{t('Customer')}</th><th>{t('Commodity')}</th><th>{t('Mark')}</th><th className="num">{t('Bags')}</th></tr>
                </thead>
                <tbody>
                  {c.lots.map((l) => (
                    <tr key={l.lotId}>
                      <td>{l.lotNumber}</td>
                      <td><span className="name-code"><span>{l.customerName}</span><span className="code">{l.customerCode}</span></span></td>
                      <td><CommodityName name={l.commodityName} /></td>
                      <td>{l.bagMark ?? '—'}</td>
                      <td className="num">{bags(l.bags)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </article>
        ))}
      </div>
    </section>
  )
}
