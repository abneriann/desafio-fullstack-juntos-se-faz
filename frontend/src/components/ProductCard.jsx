import { formatMoney } from '../lib/payments.js'

const productArtwork = {
  'agenda-clara': { className: 'agenda', title: 'Agenda Clara', subtitle: 'PLANEJAMENTO DIÁRIO' },
  'ritmo-semanal': { className: 'ritmo', title: 'Ritmo Semanal', subtitle: 'PLANEJAMENTO SEMANAL' },
  'mesa-completa': { className: 'mesa', title: 'Mesa Completa', subtitle: 'KIT DE ORGANIZAÇÃO' },
}

export default function ProductCard({ product, selected, disabled, onSelect }) {
  const artwork = productArtwork[product.id] ?? productArtwork['agenda-clara']

  return (
    <article className={`product-card${selected ? ' product-card--selected' : ''}`}>
      <div className={`product-art product-art--${artwork.className}`} aria-hidden="true">
        <div className="product-art__sheet">
          <span>{artwork.subtitle}</span>
          <strong>{artwork.title}</strong>
          <div className="product-art__lines" />
        </div>
      </div>

      <div className="product-card__content">
        <div className="product-card__heading">
          <h3>{product.name}</h3>
          <strong>{formatMoney(product.priceInCents)}</strong>
        </div>
        <p>{product.description}</p>
        <button
          type="button"
          className={selected ? 'button button--selected' : 'button button--outline'}
          aria-label={selected ? `Selecionado: ${product.name}` : `Selecionar kit: ${product.name}`}
          aria-pressed={selected}
          disabled={disabled}
          onClick={() => onSelect(product.id)}
        >
          {selected ? 'Selecionado' : 'Selecionar kit'}
        </button>
      </div>
    </article>
  )
}
