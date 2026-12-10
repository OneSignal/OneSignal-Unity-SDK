// Fills out each package's metadata in an open Publisher Portal draft
// (cloud.unity.com/assetstore/publisher/products/<id>, Package tab).
//
// Printed with the release notes by `asset-store-upload.sh --metadata-js` and run in the page.
// It returns at once and runs in the background, because it takes longer than a browser
// automation call allows. Read window.assetStoreMetadata until its status isn't 'running'.
// Used by .claude/skills/asset-store-upload/SKILL.md. Change all three together.
(release) => {
  const fill = async () => {
    const PACKAGES = [
      { name: 'com.onesignal.unitysdk.core', target: null },
      { name: 'com.onesignal.unitysdk.android', target: 'Android™' },
      { name: 'com.onesignal.unitysdk.ios', target: 'iOS' },
    ];
    const notes = release.body.replace(/\r/g, '').replace(/^Channels:.*\n/m, '').trim();

    const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
    const waitFor = async (fn, what, ms = 15000) => {
      for (const end = Date.now() + ms; Date.now() < end; await sleep(250)) {
        const v = fn();
        if (v) return v;
      }
      throw new Error(`Timed out waiting for ${what}`);
    };
    const panel = () =>
      [...document.querySelectorAll('*')].find(
        (e) => e.children.length && /^Package Metadata/.test(e.innerText || '') && e.innerText.length < 3000,
      );
    const label = (c) => {
      let e = c;
      for (let i = 0; i < 4 && !(e.textContent || '').trim(); i++) e = e.parentElement;
      return e.textContent.trim().replace('(uploaded from)', '');
    };
    const boxes = () => [...panel().querySelectorAll('input[type=checkbox]')].map((c) => ({ c, l: label(c) }));
    const set = async (c, want) => {
      if (c.checked !== want && !c.disabled) {
        c.click();
        await sleep(300);
      }
    };
    const tab = async (name) => {
      [...panel().querySelectorAll('[role=tab]')].find((t) => t.textContent.includes(name)).click();
      await sleep(800);
    };
    const saved = () => !/Saving changes/.test(document.body.innerText);

    if (panel()) {
      document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await waitFor(() => !panel(), 'the open panel to close');
    }

    const results = [];
    for (const pkg of PACKAGES) {
      const button = [...document.querySelectorAll('button')]
        .filter((b) => /package metadata/i.test(b.textContent))
        .find((b) => {
          let e = b;
          while (e && !/com\.onesignal\.unitysdk\.(core|android|ios)/.test(e.textContent)) e = e.parentElement;
          return e?.textContent.match(/com\.onesignal\.unitysdk\.(core|android|ios)/)[0] === pkg.name;
        });
      if (!button) throw new Error(`${pkg.name} isn't in the draft. Upload it first.`);
      button.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await waitFor(() => panel()?.innerText.includes(`${pkg.name}@`), `the ${pkg.name} panel`);

      await tab('Compatibility');
      for (const { c, l } of boxes()) {
        if (/^Render pipeline required/.test(l)) await set(c, false);
        // "Select all 6000.x" is disabled while the uploaded-from minor is locked, so tick each minor.
        else if (/^6000\.\d+$/.test(l)) await set(c, true);
        else if (/^20\d\d\.(x|\d+)$/.test(l)) await set(c, false);
      }
      const targeting = boxes().find((b) => /^Targeting specific builds/.test(b.l)).c;
      await set(targeting, !!pkg.target);
      if (pkg.target) {
        const more = [...panel().querySelectorAll('button')].find((b) => /Show all target builds/.test(b.textContent));
        if (more) {
          more.click();
          await sleep(500);
        }
        const all = boxes();
        for (const { c, l } of all.slice(all.findIndex((b) => b.c === targeting) + 1)) await set(c, l === pkg.target);
      }
      const checked = boxes()
        .filter((b) => b.c.checked && !/^6000\.\d+$/.test(b.l))
        .map((b) => b.l);

      await tab('Release notes');
      const textarea = await waitFor(() => document.querySelector('textarea[name=releaseNotes]'), 'the release notes field');
      if (textarea.value !== notes) {
        Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').set.call(textarea, notes);
        textarea.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText' }));
        textarea.dispatchEvent(new Event('change', { bubbles: true }));
        textarea.dispatchEvent(new Event('blur', { bubbles: true }));
      }
      await sleep(1500);
      await waitFor(saved, 'the draft to save', 30000);

      document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await waitFor(() => !panel(), `the ${pkg.name} panel to close`);
      results.push(`${pkg.name}: ${checked.join(', ')}; release notes ${textarea.value === notes ? 'set' : 'NOT set'}`);
    }

    await waitFor(saved, 'the draft to save', 30000);
    const buttons = [...document.querySelectorAll('button')].filter((b) => /package metadata/i.test(b.textContent));
    results.push(buttons.every((b) => /Edit your package metadata/.test(b.textContent)) ? 'All packages have metadata.' : 'Some packages still need metadata.');
    return results.join('\n');
  };
  window.assetStoreMetadata = { status: 'running' };
  fill().then(
    (result) => (window.assetStoreMetadata = { status: 'done', result }),
    (error) => (window.assetStoreMetadata = { status: 'failed', result: String(error) }),
  );
  return 'Started. Read window.assetStoreMetadata for the result.';
}
