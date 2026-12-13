const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const crypto = require('node:crypto');
const token = 't'.repeat(48);
const rows = [];
const sheet = {
  getLastRow: () => rows.length,
  getMaxRows: () => 100,
  getRange: (start, col, count, width) => {
    if (col === 12 && width === 1) return {setNumberFormat: format => assert.equal(format, '@')};
    assert.equal(col, 1);
    assert.equal(width, 12);
    return {
      getValues: () => rows.slice(start - 1, start - 1 + count),
      getFormulas: () => [],
      setValues: data => data.forEach((row, i) => { rows[start - 1 + i] = row; })
    };
  }
};
const context = vm.createContext({
  LockService: {getScriptLock: () => ({waitLock() {}, hasLock: () => true, releaseLock() {}})},
  PropertiesService: {getScriptProperties: () => ({getProperties: () => ({UPLOAD_TOKEN: token, SPREADSHEET_ID: 'test'})})},
  SpreadsheetApp: {openById: () => ({getSheetByName: () => sheet}), flush() {}},
  Utilities: {DigestAlgorithm: {}, Charset: {}, base64Encode: b => b.toString('base64'),
    computeDigest: (_, s) => crypto.createHash('sha256').update(s).digest()},
  ContentService: {MimeType: {}, createTextOutput: text => ({setMimeType: () => text})}
});
vm.runInContext(fs.readFileSync(__dirname + '/Code.gs', 'utf8'), context);
const send = data => JSON.parse(context.doPost({postData: {contents: JSON.stringify({token, tab:'Items', action:'read', ...data})}}));
assert.equal(send({token:'wrong'}).ok, false);
assert.equal(send({tab:'Other'}).ok, false);
const first = send({});
const item = [1001,'검','Weapon','Tier1',1,'PhysicalDamage',5,0,1,2,'설명',''];
const other = [2001,'방패','Armor','Tier1',1,'Block',5,0,2,2,'','10/11'];
const write = (revision, rows) => send({action:'write', revision, rows});
const added = write(first.revision, [item, other]);
assert.equal(added.ok, true);
assert.equal(added.rows.length, 3);
assert.equal(write(first.revision, [item]).ok, false);
assert.equal(write(added.revision, [item, item]).ok, false);
assert.equal(write(added.revision, [[...item.slice(0,10),'=SUM(A1)','']]).ok, false);
assert.equal(write(added.revision, [[...other.slice(0,11),'00/00']]).ok, false);
item[6] = 12;
const updated = write(added.revision, [item]);
assert.deepEqual(updated.rows.slice(1), [item,other]);
console.log('Apps Script mock passed');
