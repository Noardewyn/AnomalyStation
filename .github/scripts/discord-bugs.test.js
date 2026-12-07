// node --test .github/scripts/discord-bugs.test.js
const test = require('node:test');
const assert = require('node:assert');
const bugs = require('./discord-bugs.js');
const { fence, readMarker, writeMarker, newPosts, parseCommand, planCommand, isMeaningfulReply, issueTitle, issueBody, repliesComment } = bugs;

test('the fence outgrows any backtick run in the text', () => {
  const block = fence('a ```` b');
  assert.ok(block.startsWith('`````text\n') && block.endsWith('\n`````'));
  assert.ok(fence('plain').startsWith('```text\n'));
});

test('markers are read, replaced and added', () => {
  const body = 'x\n<!-- discord-post: 12 -->\n';
  assert.strictEqual(readMarker(body, 'post'), '12');
  assert.strictEqual(readMarker(body, 'synced'), null);
  assert.strictEqual(readMarker(writeMarker(body, 'post', '13'), 'post'), '13');
  assert.strictEqual(readMarker(writeMarker(body, 'synced', '20'), 'synced'), '20');
});

test('new posts: in the forum, after the cutoff, not filed, each once, oldest first', () => {
  const threads = [
    { id: '40', parent_id: 'F' }, { id: '20', parent_id: 'F' }, { id: '30', parent_id: 'F' },
    { id: '50', parent_id: 'other' }, { id: '10', parent_id: 'F' }, { id: '20', parent_id: 'F' },
  ];
  assert.deepStrictEqual(newPosts(threads, 'F', '15', new Set(['30'])).map(t => t.id), ['20', '40']);
});

test('commands', () => {
  assert.strictEqual(parseCommand('not a command'), null);
  assert.deepStrictEqual(parseCommand('!Close  fixed in 1.24'), { name: 'close', args: ['fixed', 'in', '1.24'], rest: 'fixed in 1.24' });
  assert.deepStrictEqual(planCommand(parseCommand('!close fixed in 1.24')), { kind: 'close', team: true, reason: 'fixed', comment: 'in 1.24' });
  assert.deepStrictEqual(planCommand(parseCommand('!close it works now')), { kind: 'close', team: true, reason: 'fixed', comment: 'it works now' });
  assert.deepStrictEqual(planCommand(parseCommand('!close duplicate #12 same')), { kind: 'close', team: true, reason: 'duplicate', duplicateOf: 12, comment: 'same' });
  assert.ok(planCommand(parseCommand('!close duplicate')).error);
  assert.ok(planCommand(parseCommand('!close duplicate #12abc')).error);
  assert.deepStrictEqual(planCommand(parseCommand('!priority HIGH')), { kind: 'priority', team: true, level: 'high' });
  assert.ok(planCommand(parseCommand('!priority urgent')).error);
  assert.ok(planCommand(parseCommand('!note')).error);
  assert.strictEqual(planCommand(parseCommand('!status')).team, false);
  assert.strictEqual(planCommand(parseCommand('!unknown')), null);
});

test('short replies without attachments stay in Discord', () => {
  assert.ok(!isMeaningfulReply({ content: '+1 same here' }));
  assert.ok(isMeaningfulReply({ content: '+1', attachments: [{ filename: 'a.png' }] }));
  assert.ok(isMeaningfulReply({ content: 'Happens on AMD too, only on MetaStation' }));
});

test('titles come from the post', () => {
  assert.strictEqual(issueTitle({ name: 'Door stuck' }), 'Door stuck');
  assert.strictEqual(issueTitle({ name: ' ' }), 'Bug report from Discord');
  assert.strictEqual(issueTitle({ name: 'x'.repeat(200) }).length, 120);
});

test('the body and comments: plain names, fenced text, markers even when cut', () => {
  const tags = new Map([['t1', 'Crash'], ['t2', '[x](http://evil)']]);
  const first = { content: '@someone hi', author: { username: 'p', global_name: '@Bob <b>' }, attachments: [{ filename: '@x](y).png' }] };
  const body = issueBody({ id: '99', applied_tags: ['t1', 't2', 'gone'] }, first, 'L', tags, 'Title: x');
  assert.ok(body.includes('Reported in Discord by Bob b: L') && body.includes('Tags: Crash, xhttpevil') && body.includes('xy.png'));
  assert.ok(body.includes('```text\n@someone hi\n```') && body.includes('```text\nTitle: x\n```'));
  assert.deepStrictEqual(['post', 'synced', 'state'].map(m => readMarker(body, m)), ['99', '99', 'open']);
  assert.ok(issueBody({ id: '1' }, { webhook_id: 'w', attachments: [] }, 'L', tags, null).includes('in-game bug report form'));
  const long = issueBody({ id: '7' }, { content: 'y'.repeat(70000) }, 'L', tags, null);
  assert.ok(long.length < 65536 && readMarker(long, 'post') === '7');
  const comment = repliesComment([{ content: 'see `this`', author: { username: '@x' }, attachments: [] }], 'L');
  assert.ok(comment.includes('**x**') && comment.includes('```text\nsee `this`\n```'));
});

// ---- run() against fake Discord and GitHub ----

function fakes() {
  const d = {
    posts: new Map(), threads: [], members: { team: ['R1'], player: ['R9'] }, said: [], reacted: new Set(),
  };
  const g = { issues: [], comments: [], nextNumber: 1, uploads: [], ghFails: false };
  d.cdn = new Map(); // attachment name -> its bytes
  const json = (body, status = 200) => ({ ok: status < 300, status, json: async () => body, text: async () => JSON.stringify(body) });
  global.fetch = async (url, options = {}) => {
    let m;
    if ((m = url.match(/^https:\/\/cdn\.discordapp\.com\/a\/(.+)$/)))
      return { ok: true, status: 200, arrayBuffer: async () => d.cdn.get(m[1]) };
    const path = url.replace('https://discord.com/api/v10', '');
    const method = options.method || 'GET';
    if (path === '/users/@me')
      return json({ id: 'bot' });
    if (path === '/channels/F')
      return json({ type: 15, guild_id: 'G', available_tags: [{ id: 't1', name: 'Crash' }] });
    if (path === '/guilds/G/threads/active')
      return json({ threads: d.threads });
    if (path.startsWith('/channels/F/threads/archived/public'))
      return json({ threads: [] });
    if ((m = path.match(/^\/guilds\/G\/members\/(\w+)$/)))
      return d.members[m[1]] ? json({ roles: d.members[m[1]] }) : json({}, 404);
    if ((m = path.match(/^\/channels\/(\w+)\/messages\/(\w+)\/reactions\/[^/]+\/@me$/))) {
      d.reacted[method === 'PUT' ? 'add' : 'delete'](m[2]);
      return json(null, 204);
    }
    if ((m = path.match(/^\/channels\/(\w+)\/messages\/(\w+)$/)))
      return json(d.posts.get(m[1])[0]);
    if ((m = path.match(/^\/channels\/(\w+)\/messages\?after=(\w+)/)))
      return json(d.posts.get(m[1]).filter(x => BigInt(x.id) > BigInt(m[2])).reverse());
    if ((m = path.match(/^\/channels\/(\w+)\/messages$/)) && method === 'POST') {
      // ids grow with time, as Discord's do: the next after every message there is
      const next = [...d.posts.values()].flat().reduce((max, x) => (BigInt(x.id) > max ? BigInt(x.id) : max), 0n) + 1n;
      const message = { id: String(next), author: { id: 'bot', bot: true }, type: 0, content: JSON.parse(options.body).content };
      d.posts.get(m[1]).push(message);
      d.said.push(message.content);
      d.threads.find(t => t.id === m[1]).last_message_id = message.id;
      return json(message);
    }
    throw new Error('unexpected ' + method + ' ' + path);
  };
  const find = n => g.issues.find(i => i.number === n);
  const github = {
    paginate: async (fn, params) => fn(params),
    rest: {
      issues: {
        listForRepo: async () => g.issues.map(i => ({ ...i, labels: [...i.labels] })),
        create: async p => {
          const issue = { number: g.nextNumber++, title: p.title, body: p.body, labels: p.labels.map(name => ({ name })), type: p.type, state: 'open', state_reason: null, html_url: 'U' };
          g.issues.push(issue);
          return { data: { ...issue } };
        },
        update: async p => { Object.assign(find(p.issue_number), Object.fromEntries(Object.entries(p).filter(([k]) => ['body', 'state', 'state_reason'].includes(k)))); },
        createComment: async p => { g.comments.push(p.body); },
        addLabels: async p => { find(p.issue_number).labels.push(...p.labels.map(name => ({ name }))); },
        removeLabel: async p => { const i = find(p.issue_number); i.labels = i.labels.filter(l => l.name !== p.name); },
        get: async p => ({ data: find(p.issue_number) }),
        listEventsForTimeline: async () => [],
      },
    },
  };
  const post = (id, author, content, extra = {}) => ({ id, author: { username: author.id, ...author }, content, type: 0, attachments: [], ...extra });
  const fsm = require('fs');
  const pathm = require('path');
  const gh = async (args, dir) => {
    assert.deepStrictEqual(args.slice(0, 2).concat(args.slice(3, 5)), ['issue', 'comment', '--repo', 'o/r']);
    if (g.ghFails)
      throw new Error('gh issue comment: HTTP 403');
    let body = fsm.readFileSync(args[args.indexOf('--body-file') + 1], 'utf8');
    args.forEach((a, i) => {
      if (args[i - 1] !== '--attach')
        return;
      assert.ok(fsm.existsSync(pathm.join(dir, a)));
      g.uploads.push(a.slice(2));
      body = body.split('(' + a + ')').join('(https://uploaded/' + a.slice(2) + ')');
    });
    g.comments.push(body);
  };
  const warnings = [];
  g.warnings = warnings;
  return { d, g, github, post, run: () => bugs.run({ github, context: { repo: { owner: 'o', repo: 'r' } }, core: { info() {}, warning: w => warnings.push(w) }, gh }) };
}

// Ids as Discord makes them now: the milliseconds since 2015 in the top bits, n counting on from there.
const fresh = n => String(((BigInt(Date.now()) - 1420070400000n) << 22n) + BigInt(n));

test('postTime reads the time out of an id', () => {
  assert.ok(Math.abs(bugs.postTime(fresh(0)) - Date.now()) < 1000);
  assert.strictEqual(bugs.postTime('0'), 1420070400000);
});

test('run: files a post, takes replies and commands by role, tells closes and reopens once', async () => {
  Object.assign(process.env, { DISCORD_BOT_TOKEN: 'x', DISCORD_BUG_CHANNEL_ID: 'F', DISCORD_BUG_AFTER: '', DISCORD_COMMAND_ROLE_IDS: 'R1, R2' });
  const { d, g, post, run } = fakes();
  const P = fresh(0);
  d.posts.set(P, [post(P, { id: 'w', bot: true }, 'Bug report from Alice (round 1, Meta): Door stuck', { webhook_id: 'w' })]);
  d.threads.push({ id: P, parent_id: 'F', name: 'Door stuck', last_message_id: P, applied_tags: ['t1'] });

  await run();
  assert.strictEqual(g.issues.length, 1);
  assert.ok(g.issues[0].body.includes('in-game bug report form') && g.issues[0].body.includes('Tags: Crash'));
  assert.ok(d.said[0].startsWith('🐞 Reported as GitHub issue **#1**'));
  assert.strictEqual(g.issues[0].type, 'Bug');
  await run(); // nothing new: no second issue, nothing said
  assert.strictEqual(g.issues.length, 1);
  assert.strictEqual(d.said.length, 1);

  d.posts.get(P).push(
    post(fresh(11), { id: 'player' }, '+1'),
    post(fresh(12), { id: 'team' }, '!close fixed in 1.24'),
    post(fresh(13), { id: 'player' }, 'Crashes for me too on AMD after the map loads'),
    post(fresh(14), { id: 'player' }, '!reopen'),
    post(fresh(15), { id: 'team' }, '!priority high'));
  d.threads[0].last_message_id = fresh(15);
  await run();
  const issue = g.issues[0];
  assert.deepStrictEqual([issue.state, issue.state_reason], ['closed', 'completed']);
  assert.ok(d.reacted.has(P));
  assert.ok(issue.labels.some(l => l.name === 'priority: high'));
  assert.ok(g.comments.some(c => c.startsWith('Closed from Discord by **team**: fixed.') && c.includes('```text\nin 1.24\n```')));
  const replies = g.comments.filter(c => c.startsWith('New replies'));
  assert.strictEqual(replies.length, 1);
  assert.ok(replies[0].includes('Crashes for me too') && !replies[0].includes('+1'));
  assert.deepStrictEqual(d.said.slice(1), ['✅ Closed issue **#1**: fixed.', '🔒 Only the bug team can use `!reopen`.', '🟠 Issue **#1** has priority **high** now.']);
  assert.strictEqual(readMarker(issue.body, 'state'), 'closed');

  await run(); // the close was the bot's own: nothing more to tell
  assert.strictEqual(d.said.length, 4);

  Object.assign(issue, { state: 'open', state_reason: 'reopened' }); // reopened on GitHub
  await run();
  assert.strictEqual(d.said[4], '🔄 GitHub issue **#1** was reopened.\n<U>');
  assert.ok(!d.reacted.has(P));
  await run();
  assert.strictEqual(d.said.length, 5);

  Object.assign(issue, { state: 'closed', state_reason: 'completed' }); // a merged pull request
  await run();
  assert.strictEqual(d.said[5], '✅ GitHub issue **#1** was closed: fixed.\n<U>');
  assert.ok(d.reacted.has(P));
});

test('run: a post older than a day is filed without a word, its replies still taken', async () => {
  Object.assign(process.env, { DISCORD_BOT_TOKEN: 'x', DISCORD_BUG_CHANNEL_ID: 'F', DISCORD_BUG_AFTER: '', DISCORD_COMMAND_ROLE_IDS: 'R1' });
  const { d, g, post, run } = fakes();
  d.posts.set('100', [post('100', { id: 'player' }, 'Wheelchairs do not move'), post('150', { id: 'player' }, 'Same on Meta, both kinds of wheelchair')]);
  d.threads.push({ id: '100', parent_id: 'F', name: 'Wheelchairs', last_message_id: '150' });
  await run();
  assert.strictEqual(g.issues.length, 1);
  assert.strictEqual(d.said.length, 0);
  assert.ok(g.comments.some(c => c.startsWith('New replies') && c.includes('both kinds of wheelchair')));
  assert.strictEqual(readMarker(g.issues[0].body, 'synced'), '150');
});

const PNG = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13]);
const EXE = Buffer.from('MZ\x90\x00 this program cannot be run in DOS mode', 'latin1');

test('only files whose first bytes match their kind are uploaded', () => {
  assert.strictEqual(bugs.fileKind('shot.PNG', PNG), 'image');
  assert.strictEqual(bugs.fileKind('shot.png', EXE), null);
  assert.strictEqual(bugs.fileKind('tool.exe', EXE), null);
  assert.strictEqual(bugs.fileKind('noext', PNG), null);
  assert.strictEqual(bugs.fileKind('a.jpg', Buffer.from([0xff, 0xd8, 0xff, 0xe0])), 'image');
  assert.strictEqual(bugs.fileKind('a.webp', Buffer.from('RIFF\x10\x00\x00\x00WEBPVP8 ', 'latin1')), 'image');
  assert.strictEqual(bugs.fileKind('a.mp4', Buffer.from('\x00\x00\x00\x18ftypmp42', 'latin1')), 'video');
  assert.strictEqual(bugs.fileKind('client.log', Buffer.from('line one\nline two\n')), 'text');
  assert.strictEqual(bugs.fileKind('client.log', EXE.subarray(0, 4)), null);
  assert.strictEqual(bugs.localName('7', 0, '../My shot (1).png'), '7-0-.._My_shot__1_.png');
  const files = [{ name: 'a [b].png', kind: 'image', file: 'f1.png' }, { name: 'v.mp4', kind: 'video', file: 'f2.mp4' }, { name: 'c.log', kind: 'text', text: 'boom' }];
  assert.strictEqual(bugs.filesMarkdown(files, true), '![a b.png](./f1.png)\n\n![](./f2.mp4)\n\n**c.log**\n\n```text\nboom\n```');
  assert.strictEqual(bugs.filesMarkdown(files.slice(0, 1), false), 'a b.png (in Discord)');
});

test('run: attachments are uploaded with the comment, earlier issues get theirs later, a failed upload names them', async () => {
  Object.assign(process.env, { DISCORD_BOT_TOKEN: 'x', DISCORD_BUG_CHANNEL_ID: 'F', DISCORD_BUG_AFTER: '', DISCORD_COMMAND_ROLE_IDS: 'R1' });
  const { d, g, post, run } = fakes();
  const file = (name, size = 12) => ({ filename: name, size, url: 'https://cdn.discordapp.com/a/' + name });
  d.cdn.set('old.png', PNG).set('shot.png', PNG).set('fake.png', EXE).set('tool.exe', EXE).set('reply.png', PNG).set('client.log', Buffer.from('NullReferenceException at Foo'));
  // an issue filed by an earlier version, without the files marker
  g.issues.push({ number: 1, title: 'Old', body: '<!-- discord-post: 100 -->\n<!-- discord-synced: 100 -->\n<!-- discord-state: open -->\n', labels: [{ name: 'from-discord' }], state: 'open', html_url: 'U' });
  g.nextNumber = 2;
  d.posts.set('100', [post('100', { id: 'player' }, 'An old report with a picture', { attachments: [file('old.png')] })]);
  d.threads.push({ id: '100', parent_id: 'F', name: 'Old', last_message_id: '100' });
  const P = fresh(0);
  d.posts.set(P, [post(P, { id: 'player' }, 'The door is stuck', { attachments: [file('shot.png'), file('fake.png'), file('tool.exe'), file('huge.png', 30e6), file('client.log')] })]);
  d.threads.push({ id: P, parent_id: 'F', name: 'Door', last_message_id: P });
  await run();
  const issue = g.issues[1];
  assert.strictEqual(readMarker(issue.body, 'files'), 'given');
  const attached = g.comments.find(c => c.includes(`https://uploaded/${P}-0-shot.png`));
  assert.ok(attached.startsWith('Attachments of the Discord post:') && attached.includes('NullReferenceException at Foo'));
  assert.deepStrictEqual(g.uploads.sort(), [`${P}-0-shot.png`, '100-0-old.png'].sort());
  assert.ok(g.comments.some(c => c.includes('![old.png](https://uploaded/100-0-old.png)')));
  assert.strictEqual(readMarker(g.issues[0].body, 'files'), 'given');

  const R = fresh(20);
  d.posts.get(P).push(post(R, { id: 'player' }, '', { attachments: [file('reply.png')] }));
  d.threads[1].last_message_id = R;
  await run();
  assert.ok(g.comments.some(c => c.startsWith('New replies') && c.includes(`![reply.png](https://uploaded/${R}-0-reply.png)`)));
  await run(); // nothing uploaded twice
  assert.strictEqual(g.uploads.length, 3);

  g.ghFails = true;
  const S = fresh(30);
  d.posts.get(P).push(post(S, { id: 'player' }, '', { attachments: [file('reply.png')] }));
  d.threads[1].last_message_id = S;
  await run();
  assert.ok(g.comments.at(-1).startsWith('New replies') && g.comments.at(-1).includes('reply.png (in Discord)'));
  assert.ok(g.warnings.some(w => w.includes('HTTP 403')));

  // a post's attachments that cannot be uploaded wait: no comment, no marker, and they come once the upload works
  const Q = fresh(40);
  d.cdn.set('later.png', PNG);
  d.posts.set(Q, [post(Q, { id: 'player' }, 'Lights flicker', { attachments: [file('later.png')] })]);
  d.threads.push({ id: Q, parent_id: 'F', name: 'Lights', last_message_id: Q });
  const comments = g.comments.length;
  await run();
  const later = g.issues.find(i => i.title === 'Lights');
  assert.strictEqual(readMarker(later.body, 'files'), null);
  assert.strictEqual(g.comments.length, comments);
  g.ghFails = false;
  await run();
  assert.strictEqual(readMarker(later.body, 'files'), 'given');
  assert.ok(g.comments.at(-1).includes(`![later.png](https://uploaded/${Q}-0-later.png)`));
});

test('the bot\'s messages: !status a line each, icons by state and priority', () => {
  const open = { number: 7, state: 'open', html_url: 'U', labels: [{ name: 'bug' }, { name: 'from-discord' }, { name: 'priority: high' }, { name: 'graphics' }] };
  assert.strictEqual(bugs.statusText(open, [{ number: 9, merged: false, state: 'open' }]),
    '📋 Issue **#7** is 🟢 open\nPriority: 🟠 high\nLabels: graphics\nPull requests: 🔀 #9 (open)\n<U>');
  const closed = { number: 7, state: 'closed', state_reason: 'not_planned', html_url: 'U', labels: ['bug'] };
  assert.strictEqual(bugs.statusText(closed, []), '📋 Issue **#7** is 🚫 closed: not planned\nPriority: ⚪ not set\nPull requests: none\n<U>');
});
