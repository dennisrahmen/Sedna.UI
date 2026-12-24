// btn-go in a comment
const go = document.querySelectorAll('.btn--go.btn--solid');
const pattern = /["']btn-go/;
const selected = document.querySelector('.tab[aria-selected=true]');
const byId = document.getElementById('modal-sm');
const HOOK = '.badge--warn';
go.forEach(el => {
    el.classList.add('btn--sm', late ? 'btn--warn' : 'badge--late');
    el.classList.toggle('tab--active', true);
    el.classList.add('btn--go', 'btn--solid');
    el.classList.toggle('btn-go', late);
    el.className = 'btn btn--go btn--solid';
    el.setAttribute('class', 'btn--go btn--solid');
    el.setAttribute('id', 'btn-go');
    el.setAttribute('data-follow-resume', '');
    el.innerHTML = `<b class="badge badge--warn">${count}</b><i class="badge badge-${tone}" id="btn-go"></i>`;
    el.dataset.followResume = '';
    el.style.setProperty('--shadow-float', 'none');
});
fetch('/api/btn-go');
localStorage.setItem('btn-go', 'btn-go');
sednaUi.scrollTo('orders');
window.sednaUi.surfaces.release(go[0]);
sednaUi.revealed();
