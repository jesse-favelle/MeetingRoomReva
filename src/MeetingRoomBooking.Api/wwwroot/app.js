const form = document.querySelector("#booking-form");
const bookingDate = document.querySelector("#booking-date");
const listDate = document.querySelector("#list-date");
const meetingScope = document.querySelector("#meeting-scope");
const meetingDayFilter = document.querySelector("#meeting-day-filter");
const roomSelect = document.querySelector("#room-id");
const meetingsList = document.querySelector("#meetings-list");
const formMessage = document.querySelector("#form-message");
const listMessage = document.querySelector("#list-message");
const pagination = document.querySelector("#meeting-pagination");
const previousPage = document.querySelector("#previous-page");
const nextPage = document.querySelector("#next-page");
const pageInfo = document.querySelector("#page-info");
let currentPage = 1;

function localDateValue() {
  const now = new Date();
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60_000);
  return local.toISOString().slice(0, 10);
}

function showMessage(element, text, isError = false) {
  element.textContent = text;
  element.classList.toggle("is-error", isError);
  element.classList.toggle("is-success", Boolean(text) && !isError);
}

function formatTime(value) {
  return new Intl.DateTimeFormat(undefined, {
    hour: "numeric",
    minute: "2-digit",
    timeZoneName: "short"
  }).format(new Date(value));
}

function formatDay(value) {
  return new Intl.DateTimeFormat(undefined, {
    weekday: "short",
    year: "numeric",
    month: "short",
    day: "numeric"
  }).format(new Date(value));
}

function renderMeetings(meetings) {
  meetingsList.replaceChildren();

  if (meetings.length === 0) {
    const empty = document.createElement("div");
    empty.className = "empty-state";
    empty.innerHTML = '<span class="empty-icon" aria-hidden="true">✳</span>';
    const title = document.createElement("strong");
    title.textContent = "A clear calendar.";
    const detail = document.createElement("span");
    detail.textContent = "Your meetings will show up here.";
    empty.append(title, detail);
    meetingsList.append(empty);
    return;
  }

  for (const meeting of meetings) {
    const card = document.createElement("article");
    card.className = "meeting-card";
    const time = document.createElement("div");
    time.className = "meeting-time";
    time.textContent = `${formatTime(meeting.startTime)} – ${formatTime(meeting.endTime)}`;
    const details = document.createElement("div");
    details.className = "meeting-details";
    const title = document.createElement("h3");
    title.textContent = meeting.name;
    const date = document.createElement("time");
    date.className = "meeting-date";
    date.dateTime = meeting.startTime;
    const start = new Date(meeting.startTime);
    const end = new Date(meeting.endTime);
    date.textContent = start.toDateString() === end.toDateString()
      ? formatDay(meeting.startTime)
      : `${formatDay(meeting.startTime)} – ${formatDay(meeting.endTime)}`;
    const room = document.createElement("p");
    room.textContent = meeting.roomName;
    details.append(title, date, room);
    const cancel = document.createElement("button");
    cancel.type = "button";
    cancel.className = "cancel-button";
    cancel.textContent = "Cancel";
    cancel.setAttribute("aria-label", `Cancel ${meeting.name}`);
    cancel.addEventListener("click", async () => {
      cancel.disabled = true;
      try {
        await window.meetingApi.cancelMeeting(meeting.id);
        showMessage(listMessage, "Meeting cancelled.");
        await loadMeetings();
      } catch (error) {
        showMessage(listMessage, error.message, true);
        cancel.disabled = false;
      }
    });
    card.append(time, details, cancel);
    meetingsList.append(card);
  }
}

async function loadMeetings() {
  showMessage(listMessage, "");
  try {
    const date = meetingScope.value === "all" ? null : listDate.value;
    const result = await window.meetingApi.getMeetings(date, currentPage);

    if (currentPage > Math.max(result.totalPages, 1)) {
      currentPage = Math.max(result.totalPages, 1);
      await loadMeetings();
      return;
    }

    renderMeetings(result.items);
    pagination.hidden = result.totalPages <= 1;
    previousPage.disabled = currentPage <= 1;
    nextPage.disabled = currentPage >= result.totalPages;
    pageInfo.textContent = `Page ${currentPage} of ${Math.max(result.totalPages, 1)} · ${result.totalItems} meetings`;
  } catch (error) {
    renderMeetings([]);
    pagination.hidden = true;
    showMessage(listMessage, error.message, true);
  }
}

async function loadRooms() {
  const rooms = await window.meetingApi.getRooms();
  roomSelect.replaceChildren(new Option("Choose a room", ""));
  for (const room of rooms) {
    roomSelect.add(new Option(room.name, String(room.id)));
  }
}

bookingDate.value = localDateValue();
listDate.value = bookingDate.value;
meetingScope.addEventListener("change", () => {
  meetingDayFilter.hidden = meetingScope.value === "all";
  currentPage = 1;
  loadMeetings();
});
listDate.addEventListener("change", () => {
  currentPage = 1;
  loadMeetings();
});
bookingDate.addEventListener("change", () => {
  listDate.value = bookingDate.value;
  currentPage = 1;
  loadMeetings();
});
previousPage.addEventListener("click", () => {
  if (currentPage > 1) {
    currentPage--;
    loadMeetings();
  }
});
nextPage.addEventListener("click", () => {
  currentPage++;
  loadMeetings();
});

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  showMessage(formMessage, "");

  const values = new FormData(form);
  const start = `${values.get("date")}T${values.get("startTime")}`;
  const end = `${values.get("date")}T${values.get("endTime")}`;
  const startInstant = new Date(start);
  if (new Date(end) <= startInstant) {
    showMessage(formMessage, "End time must be later than start time.", true);
    return;
  }

  const submitButton = form.querySelector('button[type="submit"]');
  submitButton.disabled = true;
  try {
    await window.meetingApi.createMeeting({
      name: values.get("name").trim(),
      startDateTime: startInstant.toISOString(),
      endDateTime: new Date(end).toISOString(),
      roomId: Number(values.get("roomId")),
      timeZone: window.meetingApi.getTimeZone()
    });
    showMessage(formMessage, "Your room is booked. See you there!");
    form.elements.name.value = "";
    form.elements.startTime.value = "";
    form.elements.endTime.value = "";
    currentPage = 1;
    await loadMeetings();
  } catch (error) {
    showMessage(formMessage, error.message, true);
  } finally {
    submitButton.disabled = false;
  }
});

Promise.all([loadRooms(), loadMeetings()]).catch((error) => {
  showMessage(formMessage, error.message, true);
});