// ─────────────────────────────────────────────────────────────
// InventoryGame ↔ Unity 동기화 웹 앱
// Item 탭과 Monster 탭을 같은 웹 앱 · 같은 공유 토큰으로 읽고 쓴다.
// 탭마다 헤더(열 순서)와 값 검사 규칙이 다르므로 SCHEMAS 에서 골라 쓴다.
// ─────────────────────────────────────────────────────────────

// 아이템 탭 헤더 (A:L). Unity ItemTable.Header 와 같아야 한다.
const HEADER = 'id,displayName,category,tier,manaCost,effectKey,value,duration,width,height,description,shape'.split(',');

// 몬스터 탭 헤더 (A:O). Unity MonsterTable.Header 와 같아야 한다.
const MONSTER_HEADER = 'id,displayName,grade,type,hp,attack,defense,physicalTaken,magicTaken,chaosTaken,actions,specialKey,specialValue,dropItemIds,description'.split(',');

// 몬스터 허용 값. Unity enum(MonsterGrade, MonsterType, MonsterActionKey, MonsterSpecialKey)과 같아야 한다.
const MONSTER_GRADES = ['Normal', 'Elite', 'MidBoss', 'FinalBoss'];
const MONSTER_TYPES = ['Physical', 'Magic', 'Buffer', 'Boss'];
const MONSTER_ACTIONS = ['Attack', 'Defend', 'Taunt', 'ManaBurn', 'Heal', 'ChargeHeavyAttack', 'StealGold',
  'DamageTakenUp', 'AllyDamageUp', 'HeavyAttack', 'SelfBuff', 'ReflectBuff'];
const MONSTER_SPECIALS = ['None', 'HideIntent', 'ForceEndTurn'];

// 탭 종류별 설정. textColumns 는 숫자로 바뀌면 안 되는 열(0부터 센 번호)이다.
const SCHEMAS = {
  item: {header: HEADER, validate: r => validate_(r), textColumns: [11], label: '아이템'},
  monster: {header: MONSTER_HEADER, validate: r => validateMonster_(r), textColumns: [10, 13, 14], label: '몬스터'}
};

// 처음 한 번: Item 탭이 있는 시트에서 실행해 토큰과 탭 이름을 저장한다.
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
    SPREADSHEET_ID: book.getId(), ITEM_TAB: sheet.getName(), MONSTER_TAB: 'Monster', UPLOAD_TOKEN: token
  });
  ui.alert('연결 설정을 저장했습니다. 웹 앱을 배포하고 Unity에 /exec 주소를 입력하세요.');
}

// Unity 에서 보내는 read / write 요청을 처리한다.
function doPost(e) {
  const lock = LockService.getScriptLock();
  try {
    const request = JSON.parse(e.postData.contents);
    const config = PropertiesService.getScriptProperties().getProperties();
    if (!config.UPLOAD_TOKEN || config.UPLOAD_TOKEN.length < 32 || request.token !== config.UPLOAD_TOKEN)
      throw Error('공유 토큰 또는 스크립트 속성을 확인하세요.');

    // 요청한 탭 이름으로 아이템/몬스터 중 어떤 규칙을 쓸지 고른다.
    // MONSTER_TAB 속성이 없으면 기본값 Monster 를 쓴다.
    const itemTab = config.ITEM_TAB || 'Items';
    const monsterTab = config.MONSTER_TAB || 'Monster';
    const kind = request.tab === itemTab ? 'item' : request.tab === monsterTab ? 'monster' : null;
    if (!kind || !['read', 'write'].includes(request.action))
      throw Error('허용되지 않은 탭 또는 요청입니다.');
    const schema = SCHEMAS[kind];

    lock.waitLock(15000);
    const sheet = SpreadsheetApp.openById(config.SPREADSHEET_ID).getSheetByName(request.tab);
    if (!sheet) throw Error('대상 탭이 없습니다.');
    const current = snapshot_(sheet, schema);
    if (request.action === 'read') return json_(current);

    // 비교한 뒤 시트가 바뀌었으면 덮어쓰지 않는다.
    if (request.revision !== current.revision) throw Error('시트가 변경됐습니다. 다시 비교하세요.');
    apply_(sheet, current.rows, request.rows, schema);
    SpreadsheetApp.flush();
    return json_(snapshot_(sheet, schema));
  } catch (error) {
    return json_({ok: false, error: String(error.message || error)});
  } finally {
    if (lock.hasLock()) lock.releaseLock();
  }
}

// 탭 전체 값을 읽고, 변경 감지용 revision(해시)을 함께 돌려준다.
function snapshot_(sheet, schema) {
  const header = schema.header;
  const count = sheet.getLastRow();
  let rows = [];
  if (count) {
    const range = sheet.getRange(1, 1, count, header.length);
    if (range.getFormulas().some(row => row.some(Boolean))) throw Error('데이터 열에 수식이 있습니다.');
    rows = range.getValues();
    if (JSON.stringify(rows[0]) !== JSON.stringify(header)) throw Error(schema.label + ' 헤더를 확인하세요.');
  }
  const revision = Utilities.base64Encode(Utilities.computeDigest(
    Utilities.DigestAlgorithm.SHA_256, JSON.stringify(rows), Utilities.Charset.UTF_8));
  return {ok: true, rows, revision};
}

// 아이템 한 행 검사 (기존 규칙 그대로)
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

// 몬스터 한 행 검사. Unity MonsterTable.Read 와 같은 규칙.
function validateMonster_(r) {
  const integer = i => Number.isInteger(r[i]) && r[i] >= 0 && r[i] <= 2147483647;
  const text = i => typeof r[i] === 'string' && !r[i].trimStart().startsWith('=');
  if (!Array.isArray(r) || r.length !== MONSTER_HEADER.length)
    throw Error('몬스터 행의 열 개수가 올바르지 않습니다.');
  // 숫자 열: id, hp, attack, defense, 받는 피해 3종, specialValue
  if (![0,4,5,6,7,8,9,12].every(integer) || r[0] <= 0 || r[4] < 1)
    throw Error('몬스터 ' + r[0] + ' 숫자 값(id, hp 등)을 확인하세요.');
  if (![1,2,3,10,11,13,14].every(text) || !r[1].trim())
    throw Error('몬스터 ' + r[0] + ' 텍스트 값을 확인하세요.');
  if (!MONSTER_GRADES.includes(r[2]) || !MONSTER_TYPES.includes(r[3]) || !MONSTER_SPECIALS.includes(r[11]))
    throw Error('몬스터 ' + r[0] + ' grade, type, specialKey 값을 확인하세요.');
  // 보스 등급 ↔ Boss 유형 짝 맞추기
  const boss = r[2] === 'MidBoss' || r[2] === 'FinalBoss';
  if (boss !== (r[3] === 'Boss')) throw Error('몬스터 ' + r[0] + ' 보스 등급은 type Boss, 그 외는 Physical·Magic·Buffer 입니다.');
  // 특수 패턴: None 이면 0, 그 외는 1 이상
  if ((r[11] === 'None') !== (r[12] === 0)) throw Error('몬스터 ' + r[0] + ' specialKey 와 specialValue 를 확인하세요.');
  // 행동: "Attack:45/Defend:35" 형식, 중복 없음, 합계 100
  const seen = new Set();
  let total = 0;
  for (const part of r[10].split('/')) {
    const m = /^\s*(\w+)\s*:\s*(\d+)\s*$/.exec(part);
    if (!m || !MONSTER_ACTIONS.includes(m[1]) || seen.has(m[1]) || Number(m[2]) <= 0)
      throw Error('몬스터 ' + r[0] + ' actions 형식을 확인하세요. 예: Attack:45/Defend:35');
    seen.add(m[1]);
    total += Number(m[2]);
  }
  if (total !== 100) throw Error('몬스터 ' + r[0] + ' 행동 확률 합계가 100이 아닙니다 (' + total + ').');
  // 드랍: 빈칸 또는 "1001/4001"
  if (r[13] && !/^\d+(\/\d+)*$/.test(r[13])) throw Error('몬스터 ' + r[0] + ' dropItemIds 형식을 확인하세요. 예: 1001/4001');
}

// 바뀐 행만 ID 위치에 덮어쓰고, 새 ID 는 맨 아래에 추가한다. 삭제는 하지 않는다.
function apply_(sheet, rows, changes, schema) {
  const header = schema.header;
  if (!Array.isArray(changes) || !changes.length) throw Error('적용할 행이 없습니다.');
  const index = new Map();
  rows.slice(1).forEach((row, i) => {
    if (row.every(x => String(x).trim() === '')) return;
    const id = Number(row[0]);
    if (!Number.isInteger(id) || id <= 0 || index.has(id)) throw Error('기존 ID 오류 또는 중복');
    index.set(id, i + 2);
  });
  const seen = new Set();
  const writes = rows.length ? [] : [[1, header]]; // 빈 탭이면 헤더부터 쓴다.
  let last = Math.max(1, rows.length);
  for (const row of changes) {
    schema.validate(row);
    if (seen.has(row[0])) throw Error('업로드 ID 중복');
    seen.add(row[0]);
    writes.push([index.get(row[0]) || ++last, row]);
  }
  const capacity = sheet.getMaxRows();
  if (last > capacity) sheet.insertRowsAfter(capacity, last - capacity);
  writes.sort((a,b) => a[0] - b[0]);
  // 연속된 행끼리 묶어서 한 번에 쓴다.
  for (let i = 0; i < writes.length;) {
    const start = writes[i][0];
    const group = [];
    while (i < writes.length && writes[i][0] === start + group.length) group.push(writes[i++][1]);
    // "1001/4001" 같은 값이 날짜·숫자로 바뀌지 않게 텍스트 서식으로 고정한다.
    for (const col of schema.textColumns) sheet.getRange(start, col + 1, group.length, 1).setNumberFormat('@');
    sheet.getRange(start, 1, group.length, header.length).setValues(group);
  }
}

function json_(value) {
  return ContentService.createTextOutput(JSON.stringify(value)).setMimeType(ContentService.MimeType.JSON);
}
