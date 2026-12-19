// How many rows of a table fit the height of the slot it stands in: the room from the grid's top
// to the slot's bottom, minus the grid's own chrome (header, filter row, pager), over one row's height.
window.dashSpecFitTableRows = function (fitId) {
  const grid = document.querySelector('[data-fit-id="' + fitId + '"]');
  const slot = grid && grid.closest('.card-diagram-slot');
  const row = grid && grid.querySelector('tbody tr.rz-data-row');
  if (!grid || !slot || !row) {
    return 0;
  }
  const rows = grid.querySelectorAll('tbody tr.rz-data-row').length;
  const body = row.parentElement;
  const chrome = grid.getBoundingClientRect().height - body.getBoundingClientRect().height;
  const room = slot.getBoundingClientRect().bottom - grid.getBoundingClientRect().top - 12;
  const fit = Math.floor((room - chrome) / row.getBoundingClientRect().height);
  return Math.max(1, rows > 0 ? fit : 0);
};
