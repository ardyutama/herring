import { createRouter, createWebHistory } from 'vue-router'
import { setDocumentTitle } from '@/shared/documentTitle'

declare module 'vue-router' {
  interface RouteMeta {
    title?: string
  }
}

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/',
      name: 'vacancy-list',
      component: () => import('@/pages/vacancies/VacancyListView.vue'),
      meta: { title: 'Vacancies' },
    },
    {
      path: '/vacancies/:id',
      name: 'vacancy-detail',
      component: () => import('@/pages/vacancy-detail/VacancyDetailView.vue'),
      props: true,
      meta: { title: 'Vacancy' },
    },
    {
      path: '/vacancies/:id/rounds/:roundId/review/:candidateId',
      name: 'candidate-review',
      component: () => import('@/pages/review/ReviewView.vue'),
      props: true,
      meta: { title: 'Candidate Review' },
    },
  ],
})

router.afterEach((to) => {
  setDocumentTitle(to.meta.title)
})
