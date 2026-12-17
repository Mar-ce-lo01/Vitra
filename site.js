'use strict';

const menu = document.querySelector('#toggle');
const bar = menu.closest('.bar');
const smallScreen = matchMedia('(max-width: 760px)');
const topics = document.querySelector('#topics');
function setMenu(open) {
  menu.setAttribute('aria-expanded', String(open));
}
function adaptLayout() {
  setMenu(false);
  if (topics) topics.open = !smallScreen.matches;
}
bar.classList.add('enhanced');
menu.hidden = false;
menu.addEventListener('click', () => setMenu(menu.getAttribute('aria-expanded') !== 'true'));
document.addEventListener('click', event => {
  if (!bar.contains(event.target) || event.target.closest('a')) setMenu(false);
});
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && menu.getAttribute('aria-expanded') === 'true') {
    setMenu(false);
    menu.focus();
  }
});
smallScreen.addEventListener('change', adaptLayout);
adaptLayout();

const viewer = document.querySelector('dialog');
if (viewer.showModal) {
  viewer.querySelector('button').onclick = () => viewer.close();
  viewer.onclick = event => {
    if (event.target === viewer) viewer.close();
  };
  document.querySelectorAll('.capture').forEach(link => {
    link.addEventListener('click', event => {
      if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      const source = link.querySelector('img');
      const image = viewer.querySelector('img');
      image.src = source.src;
      image.alt = source.alt;
      image.classList.toggle('portrait', source.naturalHeight > source.naturalWidth);
      viewer.showModal();
      image.parentElement.scrollTo(0, 0);
    });
  });
}
