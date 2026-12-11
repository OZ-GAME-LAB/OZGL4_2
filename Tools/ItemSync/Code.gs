const HEADER = 'id,displayName,category,tier,manaCost,effectKey,value,duration,width,height,description,shape'.split(',');

function setupItemSync() {
  const book = SpreadsheetApp.getActiveSpreadsheet();
  if (!book) throw Error('대상 시트의 확장 프로그램 → Apps Script에서 실행하세요.');
  const sheet = book.getSheetByName('Item');
  if (!sheet) throw Error('Item 탭을 찾을 수 없습니다.');
  const headers = sheet.getRange(1, 1, 1, HEADER.length).getValues()[0];
  if (JSON.stringify(headers) !== JSON.stringify(HEADER)) throw Error('Item 탭의 A1:L1 헤더를 확인하세요.');
  const ui = SpreadsheetApp.getUi();
  const input = ui.prompt('Unity 아이템 연결', book.getName() + ' / Item에 사용할 Unity 공유 토큰을 붙여 넣으세요. 기존 연결 설정은 교체됩니다.', ui.ButtonSet.OK_CANCEL);
  if (input.getSelectedButton() !== ui.Button.OK) return;
  const token = input.getResponseText().trim();
  if (token.length < 32) throw Error('Unity에서 생성한 공유 토큰을 사용하세요.');
  PropertiesService.getScriptProperties().setProperties({
    SPREADSHEET_ID: book.getId(), ITEM_TAB: sheet.getName(), UPLOAD_TOKEN: token
  });
  ui.alert('연결 설정을 저장했습니다. 웹 앱을 배포하고 Unity에 /exec 주소를 입력하세요.');
}

function doPost(e) {
  const lock = LockService.getScriptLock();
  try {
    const request = JSON.parse(e.postData.contents);
    const config = PropertiesService.getScriptProperties().getProperties();
    if (!config.UPLOAD_TOKEN || config.UPLOAD_TOKEN.length < 32 || request.token !== config.UPLOAD_TOKEN)
      throw Error('공유 토큰 또는 스크립트 속성을 확인하세요.');
    const tab = config.ITEM_TAB || 'Items';
    if (request.tab !== tab || !['read', 'write'].includes(request.action))
      throw Error('허용되지 않은 탭 또는 요청입니다.');
    lock.waitLock(15000);
    const sheet = SpreadsheetApp.openById(config.SPREADSHEET_ID).getSheetByName(tab);
    if (!sheet) throw Error('대상 탭이 없습니다.');
    const current = snapshot_(sheet);
    if (request.action === 'read') return json_(current);
    if (request.revision !== current.revision) throw Error('시트가 변경됐습니다. 다시 비교하세요.');
    apply_(sheet, current.rows, request.rows);
    SpreadsheetApp.flush();
    return json_(snapshot_(sheet));
  } catch (error) {
    return json_({ok: false, error: String(error.message || error)});
  } finally {
    if (lock.hasLock()) lock.releaseLock();
  }
}

function snapshot_(sheet) {
  const count = sheet.getLastRow();
  let rows = [];
  if (count) {
    const range = sheet.getRange(1, 1, count, HEADER.length);
    if (range.getFormulas().some(row => row.some(Boolean))) throw Error('A:L에 수식이 있습니다.');
    rows = range.getValues();
    if (JSON.stringify(rows[0]) !== JSON.stringify(HEADER)) throw Error('아이템 헤더를 확인하세요.');
  }
  const revision = Utilities.base64Encode(Utilities.computeDigest(
    Utilities.DigestAlgorithm.SHA_256, JSON.stringify(rows), Utilities.Charset.UTF_8));
  return {ok: true, rows, revision};
}

function validate_(r) {
  const integer = i => Number.isInteger(r[i]) && r[i] >= -2147483648 && r[i] <= 2147483647;
  if (!Array.isArray(r) || r.length !== HEADER.length ||
      ![0,4,6,7,8,9].every(integer) || r[0] <= 0 || r[4] < 0 || r[7] < 0 || r[8] < 1 || r[9] < 1 ||
      ![1,2,3,5,10].every(i => typeof r[i] === 'string' && !r[i].trimStart().startsWith('=')) ||
      !r[1].trim() || !r[5].trim() ||
      !['Weapon','Armor','Gem','Consumable'].includes(r[2]) || !['Tier1','Tier2','Tier3'].includes(r[3]) ||
      (['Gem','Consumable'].includes(r[2]) && (r[4] !== 0 || r[8] !== 1 || r[9] !== 1)))
    throw Error('아이템 행의 형식이나 값이 올바르지 않습니다.');
  if (typeof r[11] !== 'string') throw Error('shape는 텍스트여야 합니다.');
  if (r[11]) {
    const lines = r[11].split('/');
    if (!r[11].includes('1') || lines.length !== r[9] ||
        lines.some(line => line.length !== r[8] || /[^01]/.test(line)))
      throw Error('shape와 가로·세로 크기를 확인하세요.');
  }
}

function apply_(sheet, rows, changes) {
  if (!Array.isArray(changes) || !changes.length) throw Error('적용할 행이 없습니다.');
  const index = new Map();
  rows.slice(1).forEach((row, i) => {
    if (row.every(x => String(x).trim() === '')) return;
    const id = Number(row[0]);
    if (!Number.isInteger(id) || id <= 0 || index.has(id)) throw Error('기존 ID 오류 또는 중복');
    index.set(id, i + 2);
  });
  const seen = new Set();
  const writes = rows.length ? [] : [[1, HEADER]];
  let last = Math.max(1, rows.length);
  for (const row of changes) {
    validate_(row);
    if (seen.has(row[0])) throw Error('업로드 ID 중복');
    seen.add(row[0]);
    writes.push([index.get(row[0]) || ++last, row]);
  }
  const capacity = sheet.getMaxRows();
  if (last > capacity) sheet.insertRowsAfter(capacity, last - capacity);
  writes.sort((a,b) => a[0] - b[0]);
  for (let i = 0; i < writes.length;) {
    const start = writes[i][0];
    const group = [];
    while (i < writes.length && writes[i][0] === start + group.length) group.push(writes[i++][1]);
    sheet.getRange(start, HEADER.length, group.length, 1).setNumberFormat('@');
    sheet.getRange(start, 1, group.length, HEADER.length).setValues(group);
  }
}

function json_(value) {
  return ContentService.createTextOutput(JSON.stringify(value)).setMimeType(ContentService.MimeType.JSON);
}
