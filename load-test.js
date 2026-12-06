import http from 'k6/http';
import { check, group, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

// ==============================================================================
// Errify Load Test Script (k6)
// Target: Ramp-up 0 -> 1000 VUs trong 3 phut, giu 1000 VUs trong 5 phut.
// Thiet ke sat thuc te & tap trung do nang luc AI/DB:
//   - setup(): Dang nhap tao tap HttpOnly Cookie token pool + seed cau hoi.
//   - VU loop: Khong spam/retry /api/v1/auth/login; day tai truc tiep vao:
//     a. GET  /api/v1/adaptive-learning/daily-reviews/today
//     b. POST /api/v1/tutor/chat (doc luong SSE tu FakeAiTutorStreamingClient)
// ==============================================================================

const BASE_URL = (__ENV.BASE_URL || 'http://localhost:5000').replace(/\/+$/, '');
const TEST_EMAIL = __ENV.K6_TEST_EMAIL || 'loadtest@errify.local';
const TEST_PASSWORD = __ENV.K6_TEST_PASSWORD || 'LoadTest@123456!';
const FALLBACK_QUESTION_ID = __ENV.K6_QUESTION_ID || '';
const AUTH_POOL_SIZE = Math.max(1, Number(__ENV.K6_AUTH_POOL_SIZE || 5));

const sseStreamDuration = new Trend('sse_stream_duration', true);
const sseChunksReceived = new Counter('sse_chunks_received');
const sseStreamCompleted = new Rate('sse_stream_completed');

const dailyReviewExpectedStatuses = http.expectedStatuses(200, 404);

const TUTOR_PROMPTS = [
  'Giai thich giup minh loi chia dong tu trong cau nay.',
  'Tai sao dap an nay dung con cac dap an khac sai?',
  'Cho minh meo ghi nho nhanh cau truc ngu phap nay.',
  'Phan tich su hoa hop chu ngu - vi ngu cua cau hoi nay.'
];

export const options = {
  setupTimeout: '60s',
  stages: [
    { duration: '3m', target: 1000 }, // Ramp-up len 1000 VUs trong 3 phut
    { duration: '5m', target: 1000 }, // Giu 1000 VUs trong 5 phut
    { duration: '30s', target: 0 }    // Ramp-down ve 0
  ],
  thresholds: {
    http_req_failed: ['rate<0.05'],
    'http_req_duration{endpoint:login}': ['p(95)<2000'],
    'http_req_duration{endpoint:daily_reviews}': ['p(95)<1500'],
    sse_stream_duration: ['p(95)<3000'],
    sse_stream_completed: ['rate>0.95']
  }
};

function buildVuIp(vuId) {
  const octet3 = Math.floor(vuId / 250) % 250;
  const octet4 = (vuId % 250) + 1;
  return `10.10.${octet3}.${octet4}`;
}

function generateUuidV4() {
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    const v = c === 'x' ? r : (r & 0x3) | 0x8;
    return v.toString(16);
  });
}

function getHeaderCaseInsensitive(headers, name) {
  if (!headers) return '';
  const target = name.toLowerCase();
  for (const key of Object.keys(headers)) {
    if (key.toLowerCase() === target) {
      const value = headers[key];
      return Array.isArray(value) ? value.join('; ') : String(value);
    }
  }
  return '';
}

function extractAccessTokenCookie(res) {
  if (
    res.cookies &&
    res.cookies.errify_access_token &&
    res.cookies.errify_access_token.length > 0
  ) {
    return res.cookies.errify_access_token[0].value;
  }

  const setCookie = getHeaderCaseInsensitive(res.headers, 'set-cookie');
  const match = setCookie.match(/errify_access_token=([^;,\s]+)/i);
  return match ? match[1] : null;
}

function hasHttpOnlyCookie(res) {
  if (
    res.cookies &&
    res.cookies.errify_access_token &&
    res.cookies.errify_access_token.length > 0 &&
    res.cookies.errify_access_token[0].http_only === true
  ) {
    return true;
  }
  const setCookie = getHeaderCaseInsensitive(res.headers, 'set-cookie');
  return /errify_access_token=[^;]+;.*httponly/i.test(setCookie);
}

function parseSseStream(body) {
  if (!body || typeof body !== 'string') {
    return { chunkCount: 0, hasDoneEvent: false };
  }

  const frames = body.split(/\r?\n\r?\n/);
  let chunkCount = 0;
  let hasDoneEvent = false;

  for (const frame of frames) {
    const trimmed = frame.trim();
    if (!trimmed) continue;

    let eventType = 'message';
    const dataLines = [];

    for (const line of trimmed.split(/\r?\n/)) {
      if (line.startsWith('event:')) {
        eventType = line.slice(6).trim();
      } else if (line.startsWith('data:')) {
        dataLines.push(line.slice(5).trim());
      }
    }

    const payload = dataLines.join('\n');
    if (eventType === 'done' && payload === '[DONE]') {
      hasDoneEvent = true;
    } else if (payload.length > 0) {
      chunkCount += 1;
    }
  }

  return { chunkCount, hasDoneEvent };
}

function login(email, password, forwardedIp) {
  return http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email, password }),
    {
      headers: {
        'Content-Type': 'application/json',
        'X-Forwarded-For': forwardedIp,
        'X-Forwarded-Proto': 'https'
      },
      tags: { endpoint: 'login' }
    }
  );
}

export function setup() {
  const accessTokens = [];

  // Dang nhap tuan tu trong setup() de tao tap HttpOnly Cookie token pool,
  // tranh bao hoa CPU PBKDF2 va khong kich hoat nham rate limit theo IP trong luc chay tai.
  for (let i = 0; i < AUTH_POOL_SIZE; i++) {
    const setupIp = `10.10.250.${(i % 250) + 1}`;
    const loginRes = login(TEST_EMAIL, TEST_PASSWORD, setupIp);
    const token = extractAccessTokenCookie(loginRes);
    const isValid = check(loginRes, {
      'setup login status is 200': (r) => r.status === 200,
      'setup login sets errify_access_token cookie': () => Boolean(token),
      'setup login cookie is HttpOnly': (r) => hasHttpOnlyCookie(r)
    });

    if (!isValid || !token) {
      throw new Error(
        `Setup login #${i + 1} failed (status=${loginRes.status}). Kiem tra API da chay, da migrate DB va tai khoan bootstrap (${TEST_EMAIL}) hop le.`
      );
    }

    accessTokens.push(token);
  }

  const primaryIp = '10.10.250.1';
  const authHeaders = {
    'Content-Type': 'application/json',
    Cookie: `errify_access_token=${accessTokens[0]}`,
    'X-Forwarded-For': primaryIp,
    'X-Forwarded-Proto': 'https'
  };

  // Seed bo cau hoi mau neu chua co (idempotent; bo qua neu da import)
  http.post(`${BASE_URL}/api/v1/admin/questions/sample-seed/import`, null, {
    headers: authHeaders,
    responseCallback: http.expectedStatuses(200, 201, 400, 409),
    tags: { endpoint: 'setup_seed' }
  });

  // Lay danh sach questionId hop le cho /api/v1/tutor/chat
  const questionIds = [];
  const listRes = http.get(`${BASE_URL}/api/v1/admin/questions`, {
    headers: authHeaders,
    responseCallback: http.expectedStatuses(200, 403),
    tags: { endpoint: 'setup_questions' }
  });

  if (listRes.status === 200) {
    try {
      const payload = listRes.json();
      const items = Array.isArray(payload)
        ? payload
        : Array.isArray(payload?.items)
          ? payload.items
          : [];
      for (const item of items) {
        if (item && item.id) {
          questionIds.push(item.id);
        }
      }
    } catch (_) {
      // Bo qua loi parse JSON va dung fallback neu co
    }
  }

  if (questionIds.length === 0 && FALLBACK_QUESTION_ID) {
    questionIds.push(FALLBACK_QUESTION_ID);
  }

  return { accessTokens, questionIds };
}

export default function (data) {
  if (!data?.accessTokens || data.accessTokens.length === 0) {
    throw new Error('Khong co access token hop le tu setup().');
  }

  const vuIp = buildVuIp(__VU);
  const accessToken = data.accessTokens[__VU % data.accessTokens.length];

  const authedHeaders = {
    Cookie: `errify_access_token=${accessToken}`,
    'X-Forwarded-For': vuIp,
    'X-Forwarded-Proto': 'https'
  };

  let targetQuestionId =
    data.questionIds && data.questionIds.length > 0
      ? data.questionIds[(__VU + __ITER) % data.questionIds.length]
      : FALLBACK_QUESTION_ID;

  // a. Lay danh sach cau hoi on tap hang ngay
  group('a_daily_reviews', () => {
    const res = http.get(
      `${BASE_URL}/api/v1/adaptive-learning/daily-reviews/today`,
      {
        headers: authedHeaders,
        responseCallback: dailyReviewExpectedStatuses,
        tags: { endpoint: 'daily_reviews' }
      }
    );

    check(res, {
      'daily-reviews status is 200 or 404': (r) =>
        r.status === 200 || r.status === 404
    });

    if (res.status === 200) {
      try {
        const body = res.json();
        const items = Array.isArray(body?.items) ? body.items : [];
        if (items.length > 0 && items[0].questionId) {
          targetQuestionId = items[0].questionId;
        }
      } catch (_) {
        // Giu nguyen targetQuestionId tu setup
      }
    }
  });

  // b. Goi AI Tutor SSE streaming (chay qua FakeAiTutorStreamingClient)
  group('b_tutor_chat_sse', () => {
    const prompt = TUTOR_PROMPTS[(__VU + __ITER) % TUTOR_PROMPTS.length];
    const res = http.post(
      `${BASE_URL}/api/v1/tutor/chat`,
      JSON.stringify({
        sessionId: generateUuidV4(),
        questionId: targetQuestionId || generateUuidV4(),
        message: prompt
      }),
      {
        headers: {
          ...authedHeaders,
          'Content-Type': 'application/json',
          Accept: 'text/event-stream'
        },
        timeout: '30s',
        tags: { endpoint: 'tutor_chat_sse' }
      }
    );

    const contentType = getHeaderCaseInsensitive(res.headers, 'content-type');
    const sse = parseSseStream(res.body);
    const completed =
      res.status === 200 &&
      contentType.toLowerCase().includes('text/event-stream') &&
      sse.chunkCount > 0 &&
      sse.hasDoneEvent;

    sseStreamDuration.add(res.timings.duration);
    sseChunksReceived.add(sse.chunkCount);
    sseStreamCompleted.add(completed);

    check(res, {
      'tutor SSE status is 200': (r) => r.status === 200,
      'tutor SSE content-type is text/event-stream': () =>
        contentType.toLowerCase().includes('text/event-stream'),
      'tutor SSE received data chunks': () => sse.chunkCount > 0,
      'tutor SSE finished with [DONE]': () => sse.hasDoneEvent
    });
  });

  sleep(1);
}
