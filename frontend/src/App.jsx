import { useEffect, useRef, useState } from 'react'
import Checkout from './components/Checkout.jsx'
import PaymentLookup from './components/PaymentLookup.jsx'
import ProductCard from './components/ProductCard.jsx'
import { listProducts } from './lib/api.js'
import { getRecentPaymentId, rememberPayment } from './lib/payments.js'

function Brand() {
  return (
    <a className="brand" href="#inicio" aria-label="Mesa Clara, início">
      <span className="brand__mark" aria-hidden="true"><i /><i /><i /></span>
      <span>Mesa Clara</span>
    </a>
  )
}

function focusOrder() {
  const heading = document.getElementById('checkout-title')
  heading?.focus({ preventScroll: true })
  heading?.scrollIntoView({ block: 'nearest' })
}

export default function App() {
  const [products, setProducts] = useState([])
  const [productId, setProductId] = useState('')
  const [catalogState, setCatalogState] = useState({ loading: true, error: '' })
  const [checkoutBusy, setCheckoutBusy] = useState(false)
  const [recentPaymentId, setRecentPaymentId] = useState(getRecentPaymentId)
  const moveFocusToOrder = useRef(false)
  const selectedProduct = products.find((product) => product.id === productId)

  async function loadCatalog() {
    setCatalogState({ loading: true, error: '' })

    try {
      const available = await listProducts()
      setProducts(available)
      setProductId(available[0]?.id ?? '')
      setCatalogState({ loading: false, error: '' })
    } catch (error) {
      setCatalogState({ loading: false, error: error.message })
    }
  }

  useEffect(() => { void loadCatalog() }, [])

  useEffect(() => {
    if (!moveFocusToOrder.current) return

    moveFocusToOrder.current = false
    focusOrder()
  }, [productId])

  function selectProduct(id) {
    if (id === productId) {
      focusOrder()
      return
    }

    moveFocusToOrder.current = true
    setProductId(id)
  }

  function onPaymentCreated(id) {
    rememberPayment(id)
    setRecentPaymentId(id)
  }

  return (
    <>
      <a className="skip-link" href="#conteudo">Pular para o conteúdo</a>
      <header className="site-header" id="inicio">
        <div className="container site-header__inner">
          <Brand />
          <nav aria-label="Navegação principal">
            <a href="#kits">Kits digitais</a>
            <a href="#consulta">Consultar pagamento</a>
          </nav>
          <span className="sandbox-label"><i aria-hidden="true" /> Ambiente de teste</span>
        </div>
      </header>

      <main className="container" id="conteudo" tabIndex={-1}>
        <section className="hero" aria-labelledby="hero-title">
          <img className="hero__image" src="/images/mesa-clara-hero.webp" alt="" fetchPriority="high" />
          <div className="hero__content">
            <p className="eyebrow hero__eyebrow"><span aria-hidden="true" /> Papelaria digital</p>
            <h1 id="hero-title">Mais espaço<br />para o essencial.</h1>
            <p>Kits digitais para organizar suas tarefas, planejar a semana e deixar as ideias no lugar.</p>
            <a href="#kits" className="button button--accent">Ver kits digitais</a>
          </div>
        </section>

        <div id="kits" className="shop">
          <section className="catalog" aria-labelledby="catalog-title">
            <p className="eyebrow">Coleção digital</p>
            <h2 id="catalog-title">Escolha seu kit</h2>
            <p className="catalog__description">Cada kit inclui páginas de planejamento em PDF.</p>

            {catalogState.loading && <p className="message" role="status">Carregando kits…</p>}
            {catalogState.error && (
              <div className="message message--error">
                <p role="alert">{catalogState.error}</p>
                <button type="button" className="text-button" onClick={loadCatalog}>Recarregar catálogo</button>
              </div>
            )}
            {!catalogState.loading && !catalogState.error && products.length === 0 && (
              <p className="message">Nenhum kit disponível no momento.</p>
            )}

            <div className="product-grid">
              {products.map((product) => (
                <ProductCard
                  key={product.id}
                  product={product}
                  selected={product.id === productId}
                  disabled={checkoutBusy}
                  onSelect={selectProduct}
                />
              ))}
            </div>
          </section>

          <Checkout
            key={productId}
            product={selectedProduct}
            onPaymentCreated={onPaymentCreated}
            busy={checkoutBusy}
            setBusy={setCheckoutBusy}
          />
        </div>

        <PaymentLookup recentPaymentId={recentPaymentId} />
      </main>

      <footer className="site-footer">
        <div className="container site-footer__inner">
          <Brand />
          <p>Demonstração de loja e pagamentos em sandbox.</p>
        </div>
      </footer>
    </>
  )
}
