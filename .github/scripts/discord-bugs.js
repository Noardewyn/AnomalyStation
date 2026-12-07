// The Discord bug report forum and its GitHub issues, run every few minutes by .github/workflows/discord-bugs.yml:
// - a new post (the server's in-game reports from BUG_REPORT_WEBHOOK_URL, or a player's own) becomes an issue, and the bot answers
//   in the post with its link (a post older than a day is filed without an answer);
// - replies in a filed post become issue comments, but for short ones without attachments ("+1", "same");
// - a reply that is a command (COMMANDS below) from a member with one of the roles in DISCORD_COMMAND_ROLE_IDS changes the issue;
// - an issue closed or reopened on GitHub (a merged pull request, by hand or by a command) is told in its post, and a closed one has the bot's ✅ on the post.
// - attachments stay in Discord: the issue names them and links the post, so nothing a player uploads is copied to GitHub.
// Discord text is untrusted: it only ever goes into fenced blocks, never into markdown, a command line or a URL; the issue number a
// command acts on is the one the bot filed for that post, never one taken from the text. The state lives in hidden markers in the
// issue bodies (the post's id, the last reply synced, the state last told in Discord), so nothing is kept elsewhere.

const API = 'https://discord.com/api/v10';
const LABEL = 'from-discord';
const MAX_TEXT = 60000; // GitHub's issue body and comment limit is 65536 characters
const MAX_NEW_ISSUES = 10; // per run, against a flood of posts
const MIN_REPLY = 20; // a shorter reply without attachments stays in Discord
const FRESH_MS = 24 * 60 * 60 * 1000; // a newer post gets the bot's answer when it is filed
const DONE = '✅';
const PRIORITIES = ['critical', 'high', 'normal', 'low'];
const CLOSE_REASONS = { fixed: 'completed', notplanned: 'not_planned', duplicate: 'not_planned' };
// How the bot's messages in Discord look: an icon first, then the issue and what happened.
const PRIORITY_ICONS = { critical: '🔴', high: '🟠', normal: '🟡', low: '🔵' };
const CLOSE_ICONS = { fixed: '✅', notplanned: '🚫', duplicate: '🔁' };
const HELP = [
  '📋 **Commands**, written as a reply in the post:',
  '- `!status`: the issue\'s state, priority and pull requests',
  '- `!help`: this list',
  '🛠️ **For the bug team:**',
  '- `!close [fixed|notplanned|duplicate #N] [comment]`: close the issue',
  '- `!reopen [comment]`: open it again',
  '- `!priority critical|high|normal|low`: set its priority',
  '- `!note <text>`: add a note to the issue',
].join('\n');
const HINT = '-# 📋 `!status` · `!help` · for the bug team: `!close` · `!reopen` · `!priority` · `!note`';

// ---- pure parts (discord-bugs.test.js) ----

// A fenced block whose fence is longer than any backtick run in the text, so the text cannot break out of it.
function fence(text) {
  const longest = Math.max(2, ...(text.match(/`+/g) || []).map(run => run.length));
  const f = '`'.repeat(longest + 1);
  return `${f}text\n${text}\n${f}`;
}

// The bot's markers come last in the body, after the player's text: a marker written into that text comes first and is never the one
// read or replaced.
function lastMarker(body, name) {
  return [...(body || '').matchAll(new RegExp(`<!-- discord-${name}: (\\w+) -->`, 'g'))].at(-1);
}

function readMarker(body, name) {
  return lastMarker(body, name)?.[1] ?? null;
}

function writeMarker(body, name, value) {
  const line = `<!-- discord-${name}: ${value} -->`;
  const m = lastMarker(body, name);
  return m ? body.slice(0, m.index) + line + body.slice(m.index + m[0].length) : `${body.replace(/\n*$/, '\n')}${line}\n`;
}

const newer = (a, b) => BigInt(a) > BigInt(b);

// When a Discord id was made: its top bits are milliseconds since 2015 (Discord's snowflakes).
function postTime(id) {
  return Number((BigInt(id) >> 22n) + 1420070400000n);
}
const byId = (a, b) => (BigInt(a.id) < BigInt(b.id) ? -1 : 1);

// The forum's posts not filed yet, oldest first: the active and archived lists overlap while a post is being archived.
function newPosts(threads, forumId, after, filed) {
  const posts = new Map(threads.filter(t => t.parent_id === forumId).map(t => [t.id, t]));
  return [...posts.values()].filter(t => newer(t.id, after) && !filed.has(t.id)).sort(byId);
}

// "!close duplicate #12 same as the door one" -> { name: 'close', args: ['duplicate', '#12', ...], rest: 'duplicate #12 same ...' }
function parseCommand(content) {
  const m = (content || '').trim().match(/^!(\w+)\b\s*([\s\S]*)$/);
  if (!m)
    return null;
  const rest = m[2].trim();
  return { name: m[1].toLowerCase(), args: rest ? rest.split(/\s+/) : [], rest };
}

// What a command does to the issue, or an error to answer with; null for a command this bot does not know.
// Only !status is for everyone; the rest need a role.
function planCommand(command) {
  const { name, args, rest } = command;
  switch (name) {
    case 'status':
      return { kind: 'status', team: false };
    case 'help':
      return { kind: 'help', team: false };
    case 'close': {
      const reason = (args[0] || '').toLowerCase();
      if (!(reason in CLOSE_REASONS))
        return { kind: 'close', team: true, reason: 'fixed', comment: rest };
      if (reason === 'duplicate') {
        const of = (args[1] || '').match(/^#?(\d+)$/);
        if (!of)
          return { error: 'Write the issue it duplicates: `!close duplicate #12`.' };
        return { kind: 'close', team: true, reason, duplicateOf: Number(of[1]), comment: args.slice(2).join(' ') };
      }
      return { kind: 'close', team: true, reason, comment: args.slice(1).join(' ') };
    }
    case 'reopen':
      return { kind: 'reopen', team: true, comment: rest };
    case 'priority': {
      const level = (args[0] || '').toLowerCase();
      return PRIORITIES.includes(level) ? { kind: 'priority', team: true, level } : { error: 'Priorities: ' + PRIORITIES.join(', ') + '.' };
    }
    case 'note':
      return rest ? { kind: 'note', team: true, comment: rest } : { error: 'Write the note: `!note <text>`.' };
    default:
      return null;
  }
}

function isMeaningfulReply(message) {
  return (message.attachments || []).length > 0 || (message.content || '').trim().length >= MIN_REPLY;
}

// Names, file names and tags as plain words: nothing that markdown, a mention (@) or a link could make something of.
function plain(text) {
  return (text || '').replace(/[^\p{L}\p{N} ._-]/gu, '').trim();
}

function displayName(message) {
  return plain(message.member?.nick || message.author?.global_name || message.author?.username) || 'unknown';
}

function attachmentNames(message) {
  return (message.attachments || []).map(a => plain(a.filename)).join(', ');
}

// GitHub's reason a closed issue was closed, as the bot's close reasons (CLOSE_ICONS).
function closeReason(stateReason) {
  return stateReason === 'not_planned' ? 'notplanned' : stateReason === 'duplicate' ? 'duplicate' : 'fixed';
}

function reasonText(stateReason) {
  return { fixed: 'fixed', notplanned: 'not planned', duplicate: 'duplicate' }[closeReason(stateReason)];
}

// The !status answer: the state, the priority, the other labels and the pull requests, a line each.
function statusText(issue, prs) {
  const labels = issue.labels.map(l => (typeof l === 'string' ? l : l.name));
  const level = labels.find(l => l.startsWith('priority: '))?.slice('priority: '.length);
  const others = labels.filter(l => l !== LABEL && l !== 'bug' && !l.startsWith('priority: '));
  const state = issue.state === 'open' ? '🟢 open' : `${CLOSE_ICONS[closeReason(issue.state_reason)]} closed: ${reasonText(issue.state_reason)}`;
  return [
    `📋 Issue **#${issue.number}** is ${state}`,
    `Priority: ${level in PRIORITY_ICONS ? `${PRIORITY_ICONS[level]} ${level}` : '⚪ not set'}`,
    ...(others.length ? [`Labels: ${others.join(', ')}`] : []),
    `Pull requests: ${prs.length ? prs.map(pr => `🔀 #${pr.number} (${pr.merged ? 'merged' : pr.state})`).join(', ') : 'none'}`,
    `<${issue.html_url}>`,
  ].join('\n');
}

function issueTitle(post) {
  const title = (post.name || '').trim() || 'Bug report from Discord';
  return title.length > 120 ? title.slice(0, 117) + '...' : title;
}

// first: the post's first message (null when it was deleted); tagNames: the forum's tag ids to names.

function issueBody(post, first, link, tagNames, reportText) {
  const who = !first ? 'an unknown author' : first.webhook_id ? 'the in-game bug report form' : displayName(first);
  const tags = (post.applied_tags || []).map(id => plain(tagNames.get(id))).filter(Boolean).join(', ') || 'none';
  let body = `Reported in Discord by ${who}: ${link}\n\nTags: ${tags}\n\nAttachments (in Discord): ${(first && attachmentNames(first)) || 'none'}\n\n`;
  if (first?.content)
    body += `**Message**\n\n${fence(first.content)}\n\n`;
  if (reportText)
    body += `**report.txt**\n\n${fence(reportText)}\n\n`;
  if (body.length > MAX_TEXT)
    body = body.slice(0, MAX_TEXT) + '\n\n(cut: the full report is in Discord)\n';
  return `${body}<!-- discord-post: ${post.id} -->\n<!-- discord-synced: ${post.id} -->\n<!-- discord-state: open -->\n`
}

// The replies of one run as one comment, each in its own block.
function repliesComment(replies, link) {
  let text = `New replies in Discord (${link}):\n\n`;
  for (const r of replies) {
    const files = attachmentNames(r);
    text += `**${displayName(r)}**${files ? ` (attachments in Discord: ${files})` : ''}\n\n`;
    if (r.content)
      text += fence(r.content) + '\n\n';
  }
  return text.length > MAX_TEXT ? text.slice(0, MAX_TEXT) + '\n\n(cut: read the rest in Discord)\n' : text;
}

// ---- Discord and GitHub ----

async function discord(token, method, path, body, allowMissing = false) {
  for (let attempt = 0; ; attempt++) {
    const response = await fetch(API + path, {
      method,
      headers: { Authorization: `Bot ${token}`, ...(body ? { 'Content-Type': 'application/json' } : {}) },
      body: body ? JSON.stringify(body) : undefined,
    });
    if (response.status === 429 && attempt < 3) {
      const wait = Number((await response.json()).retry_after || 1);
      await new Promise(resolve => setTimeout(resolve, Math.min(wait, 10) * 1000));
      continue;
    }
    if (allowMissing && (response.status === 404 || response.status === 403))
      return null;
    if (!response.ok)
      throw new Error(`Discord ${method} ${path}: HTTP ${response.status} ${await response.text()}`);
    return response.status === 204 ? null : response.json();
  }
}

// The ✅ on a post's first message while its issue is closed; nothing when the bot may not react there (no Add Reactions).
async function markClosed(token, postId, closed) {
  await discord(token, closed ? 'PUT' : 'DELETE', `/channels/${postId}/messages/${postId}/reactions/${encodeURIComponent(DONE)}/@me`, null, true);
}

// A message in a post, mentioning nobody whatever it says; its id, or null when the post is gone or locked.
async function say(token, postId, content, replyTo) {
  const message = await discord(token, 'POST', `/channels/${postId}/messages`, {
    content: content.slice(0, 1900),
    allowed_mentions: { parse: [] },
    ...(replyTo ? { message_reference: { message_id: replyTo, fail_if_not_exists: false } } : {}),
  }, true);
  return message?.id ?? null;
}

async function reportText(first) {
  const file = (first?.attachments || []).find(a => a.filename === 'report.txt' && a.size <= MAX_TEXT);
  if (!file || !/^https:\/\/(cdn|media)\.discordapp\.(com|net)\//.test(file.url))
    return null;
  const response = await fetch(file.url);
  return response.ok ? (await response.text()).slice(0, MAX_TEXT) : null;
}

async function run({ github, context, core }) {
  const token = process.env.DISCORD_BOT_TOKEN;
  const forumId = process.env.DISCORD_BUG_CHANNEL_ID;
  if (!token || !forumId)
    throw new Error('Set the DISCORD_BOT_TOKEN secret and the DISCORD_BUG_CHANNEL_ID variable (.github/workflows/discord-bugs.yml).');
  const after = process.env.DISCORD_BUG_AFTER || '0';
  const teamRoles = new Set((process.env.DISCORD_COMMAND_ROLE_IDS || '').split(',').map(s => s.trim()).filter(Boolean));
  const repo = context.repo;

  const bot = await discord(token, 'GET', '/users/@me');
  const forum = await discord(token, 'GET', `/channels/${forumId}`);
  if (forum.type !== 15)
    throw new Error(`Channel ${forumId} is not a forum channel (type ${forum.type}).`);
  const guild = forum.guild_id;
  const tagNames = new Map((forum.available_tags || []).map(t => [t.id, t.name]));
  const active = await discord(token, 'GET', `/guilds/${guild}/threads/active`);
  const archived = await discord(token, 'GET', `/channels/${forumId}/threads/archived/public?limit=100`);
  const threads = [...active.threads, ...archived.threads].filter(t => t.parent_id === forumId);
  const postLink = id => `https://discord.com/channels/${guild}/${id}`;

  const issues = await github.paginate(github.rest.issues.listForRepo, { ...repo, labels: LABEL, state: 'all', per_page: 100 });
  const issueOfPost = new Map(issues.map(i => [readMarker(i.body, 'post'), i]).filter(([post]) => post));

  const members = new Map();
  async function isTeam(message) {
    if (message.webhook_id || !message.author)
      return false;
    if (!members.has(message.author.id))
      members.set(message.author.id, await discord(token, 'GET', `/guilds/${guild}/members/${message.author.id}`, null, true));
    return (members.get(message.author.id)?.roles || []).some(r => teamRoles.has(r));
  }

  // 1. New posts become issues.
  const posts = newPosts(threads, forumId, after, new Set(issueOfPost.keys())).slice(0, MAX_NEW_ISSUES);
  for (const post of posts) {
    const first = await discord(token, 'GET', `/channels/${post.id}/messages/${post.id}`, null, true); // a post's first message has its id
    if (first?.author?.bot && !first.webhook_id)
      continue;
    const { data: issue } = await github.rest.issues.create({
      ...repo,
      title: issueTitle(post),
      body: issueBody(post, first, postLink(post.id), tagNames, await reportText(first)),
      labels: ['bug', LABEL],
      type: 'Bug', // the repository's issue type, beside the label
    });
    issueOfPost.set(post.id, issue);
    // An older post (the forum's reports from before the bot) is filed without a word, so its followers get no notification.
    const said = Date.now() - postTime(post.id) < FRESH_MS
      && await say(token, post.id, `🐞 Reported as GitHub issue **#${issue.number}**: <${issue.html_url}>\n${HINT}`);
    if (said) {
      issue.body = writeMarker(issue.body, 'synced', said);
      await github.rest.issues.update({ ...repo, issue_number: issue.number, body: issue.body });
    }
    core.info(`post ${post.id} -> issue #${issue.number}${said ? '' : ' (no answer in the post)'}`);
  }

  // 2. Replies and commands in filed posts.
  for (const thread of threads) {
    const issue = issueOfPost.get(thread.id);
    const synced = issue && readMarker(issue.body, 'synced');
    if (!issue || !synced || !thread.last_message_id || !newer(thread.last_message_id, synced))
      continue;
    const messages = (await discord(token, 'GET', `/channels/${thread.id}/messages?after=${synced}&limit=100`)).sort(byId);
    // Discord answers with no messages, not an error, when the bot may not read the channel's history, or when the newest was deleted.
    if (!messages.length)
      core.warning(`post of issue #${issue.number}: its newest message (${new Date(postTime(thread.last_message_id)).toISOString()}) cannot be read; deleted, or the bot lacks Read Message History`);
    let last = synced;
    const replies = [];
    for (const message of messages) {
      last = message.id;
      if (message.author?.id === bot.id || (message.author?.bot && !message.webhook_id) || (message.type !== 0 && message.type !== 19))
        continue;
      const command = parseCommand(message.content);
      const plan = command && planCommand(command);
      if (!plan) {
        if (isMeaningfulReply(message))
          replies.push(message);
        continue;
      }
      let answer;
      if (plan.error)
        answer = `⚠️ ${plan.error}`;
      else if (plan.team && !(await isTeam(message)))
        answer = `🔒 Only the bug team can use \`!${command.name}\`.`;
      else
        answer = await apply(plan, issue, message);
      const said = await say(token, thread.id, answer, message.id);
      if (said)
        last = said;
    }
    if (replies.length)
      await github.rest.issues.createComment({ ...repo, issue_number: issue.number, body: repliesComment(replies, postLink(thread.id)) });
    issue.body = writeMarker(issue.body, 'synced', last);
    await github.rest.issues.update({ ...repo, issue_number: issue.number, body: issue.body });
  }

  async function apply(plan, issue, message) {
    const who = displayName(message);
    const note = text => (text ? `\n\n${fence(text)}` : '');
    const number = issue.number;
    switch (plan.kind) {
      case 'help':
        return HELP;
      case 'status': {
        const { data: now } = await github.rest.issues.get({ ...repo, issue_number: number });
        const prs = (await github.paginate(github.rest.issues.listEventsForTimeline, { ...repo, issue_number: number, per_page: 100 }))
          .filter(e => e.event === 'cross-referenced' && e.source?.issue?.pull_request)
          .map(e => ({ number: e.source.issue.number, merged: !!e.source.issue.pull_request.merged_at, state: e.source.issue.state }));
        return statusText(now, prs);
      }
      case 'close': {
        const why = plan.reason === 'duplicate' ? `Duplicate of #${plan.duplicateOf}` : plan.reason === 'notplanned' ? 'not planned' : 'fixed';
        await github.rest.issues.createComment({ ...repo, issue_number: number, body: `Closed from Discord by **${who}**: ${why}.${note(plan.comment)}` });
        if (plan.reason === 'duplicate')
          await github.rest.issues.addLabels({ ...repo, issue_number: number, labels: ['duplicate'] });
        await github.rest.issues.update({ ...repo, issue_number: number, state: 'closed', state_reason: CLOSE_REASONS[plan.reason] });
        Object.assign(issue, { state: 'closed', state_reason: CLOSE_REASONS[plan.reason] }); // so step 3 has nothing to tell
        issue.body = writeMarker(issue.body, 'state', 'closed');
        await markClosed(token, readMarker(issue.body, 'post'), true);
        return `${CLOSE_ICONS[plan.reason]} Closed issue **#${number}**: ${plan.reason === 'duplicate' ? `duplicate of #${plan.duplicateOf}` : why}.`;
      }
      case 'reopen':
        await github.rest.issues.createComment({ ...repo, issue_number: number, body: `Reopened from Discord by **${who}**.${note(plan.comment)}` });
        await github.rest.issues.update({ ...repo, issue_number: number, state: 'open' });
        Object.assign(issue, { state: 'open', state_reason: 'reopened' });
        issue.body = writeMarker(issue.body, 'state', 'open');
        await markClosed(token, readMarker(issue.body, 'post'), false);
        return `🔄 Reopened issue **#${number}**.`;
      case 'priority': {
        const old = issue.labels.map(l => (typeof l === 'string' ? l : l.name)).filter(l => l.startsWith('priority: '));
        for (const label of old)
          await github.rest.issues.removeLabel({ ...repo, issue_number: number, name: label });
        await github.rest.issues.addLabels({ ...repo, issue_number: number, labels: [`priority: ${plan.level}`] });
        issue.labels = issue.labels.filter(l => !old.includes(typeof l === 'string' ? l : l.name)).concat([{ name: `priority: ${plan.level}` }]);
        return `${PRIORITY_ICONS[plan.level]} Issue **#${number}** has priority **${plan.level}** now.`;
      }
      case 'note':
        await github.rest.issues.createComment({ ...repo, issue_number: number, body: `Note from Discord by **${who}**:${note(plan.comment)}` });
        return `📝 Added the note to issue **#${number}**.`;
    }
    return HELP;
  }

  // 3. Closes and reopens on GitHub, told in the post.
  for (const [postId, issue] of issueOfPost) {
    const told = readMarker(issue.body, 'state');
    if (!told || told === issue.state)
      continue;
    const text = issue.state === 'closed'
      ? `${CLOSE_ICONS[closeReason(issue.state_reason)]} GitHub issue **#${issue.number}** was closed: ${reasonText(issue.state_reason)}.\n<${issue.html_url}>`
      : `🔄 GitHub issue **#${issue.number}** was reopened.\n<${issue.html_url}>`;
    const said = await say(token, postId, text);
    await markClosed(token, postId, issue.state === 'closed');
    issue.body = writeMarker(issue.body, 'state', issue.state);
    if (said && newer(said, readMarker(issue.body, 'synced') || '0'))
      issue.body = writeMarker(issue.body, 'synced', said);
    await github.rest.issues.update({ ...repo, issue_number: issue.number, body: issue.body });
  }

  core.info(`${posts.length} new post(s)`);
}

module.exports = {
  run, fence, readMarker, writeMarker, postTime, statusText, newPosts, parseCommand, planCommand, isMeaningfulReply, issueTitle, issueBody, repliesComment,
};
