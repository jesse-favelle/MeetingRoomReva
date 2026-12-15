const browserTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

window.meetingApi = {
  getTimeZone() {
    return browserTimeZone;
  },

  async request(path, options = {}) {
    const response = await fetch(path, {
      ...options,
      headers: { "Content-Type": "application/json", ...options.headers }
    });

    if (!response.ok) {
      const body = await response.json().catch(() => null);
      throw new Error(body?.error?.message || "Something went wrong. Please try again.");
    }

    if (response.status === 204) return null;
    return response.json();
  },

  getRooms() {
    return this.request("/rooms");
  },

  getMeetings(date, page = 1, pageSize = 20) {
    const query = new URLSearchParams({ page, pageSize });
    if (date) {
      query.set("date", date);
      query.set("timeZone", browserTimeZone);
    }
    return this.request(`/meetings?${query}`);
  },

  createMeeting(meeting) {
    return this.request("/meeting", {
      method: "POST",
      body: JSON.stringify(meeting)
    });
  },

  cancelMeeting(id) {
    return this.request("/meeting", {
      method: "DELETE",
      body: JSON.stringify({ id })
    });
  }
};