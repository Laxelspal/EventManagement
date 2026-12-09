import { Outlet } from 'react-router-dom'
import { Footer } from './Footer'
import { Header } from './Header'

export function AppLayout() {
  return (
    <div className="flex min-h-screen flex-col">
      <Header />
      <main className="mx-auto w-full max-w-[1280px] min-w-0 flex-1 px-5 py-6">
        <Outlet />
      </main>
      <Footer />
    </div>
  )
}
