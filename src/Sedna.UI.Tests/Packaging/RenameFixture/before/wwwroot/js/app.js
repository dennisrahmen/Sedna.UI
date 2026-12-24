// btn-go in a comment
const go = document.querySelectorAll('.btn-go');
const pattern = /["']btn-go/;
const selected = document.querySelector('.tab.tab--active');
const byId = document.getElementById('modal-sm');
const HOOK = '.badge-warn';
go.forEach(el => {
    el.classList.add('btn-sm', late ? 'btn-warn' : 'badge-late');
    el.classList.toggle('tab--active', true);
    el.classList.add('btn-go');
    el.classList.toggle('btn-go', late);
    el.className = 'btn btn-go';
    el.setAttribute('class', 'btn-go');
    el.setAttribute('id', 'btn-go');
    el.setAttribute('data-output-follow', '');
    el.innerHTML = `<b class="badge badge-warn">${count}</b><i class="badge badge-${tone}" id="btn-go"></i>`;
    el.dataset.outputFollow = '';
    el.style.setProperty('--shadow-flyout', 'none');
});
fetch('/api/btn-go');
localStorage.setItem('btn-go', 'btn-go');
sednaUi.reveal('orders');
window.sednaUi.graph.release(go[0]);
sednaUi.revealed();
