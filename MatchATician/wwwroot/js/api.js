/* api.js — Fetch wrapper with anti-forgery token + 409 handling (#25) */
(function (global) {
  'use strict';

  class ApiError extends Error {
    constructor(status, body) {
      super((body && body.message) || ('Request failed (' + status + ')'));
      this.name = 'ApiError';
      this.status = status;   // HTTP status, e.g. 409
      this.body = body;       // parsed JSON body (or null)
    }
    get isConflict() { return this.status === 409; }
  }

  // Reads the hidden input rendered by @Html.AntiForgeryToken()
  function getToken() {
    var el = document.querySelector('input[name="__RequestVerificationToken"]');
    return el ? el.value : '';
  }

  async function request(method, url, body) {
    var headers = { 'Accept': 'application/json' };
    var opts = { method: method, headers: headers, credentials: 'same-origin' };

    if (body !== undefined) {
      headers['Content-Type'] = 'application/json';
      opts.body = JSON.stringify(body);
    }
    if (method !== 'GET') {
      // Program.cs must contain: builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");
      headers['RequestVerificationToken'] = getToken();
    }

    var res = await fetch(url, opts);
    var text = await res.text();
    var data = null;
    if (text) { try { data = JSON.parse(text); } catch (e) { data = null; } }

    if (res.status === 401) {
      var loginUrl = new URL(document.body.dataset.loginUrl || '/Account/Login', window.location.origin);
      var returnUrl = location.pathname + location.search + location.hash;
      loginUrl.searchParams.set('returnUrl', returnUrl);
      window.location.assign(loginUrl.toString());
      throw new ApiError(401, data);
    }
    if (!res.ok) throw new ApiError(res.status, data); // 409 lands here with body.existingPicks
    return data;
  }

  global.Api = {
    ApiError: ApiError,
    get:  function (url)       { return request('GET', url); },
    post: function (url, body) { return request('POST', url, body === undefined ? {} : body); },

    // --- /api/deck contract (agreed in #24) ---
    getDeck:  function (position) {
      return request('GET', '/api/deck' + (position ? '?position=' + encodeURIComponent(position) : ''));
    },
    decide:   function (candidateId, decision) { // decision: "Match" | "Pass"
      return request('POST', '/api/deck/decision', { candidateId: candidateId, decision: decision });
    },
    replace:  function (newCandidateId, removeCandidateId) {
      return request('POST', '/api/deck/replace', { newCandidateId: newCandidateId, removeCandidateId: removeCandidateId });
    }
  };
})(window);
