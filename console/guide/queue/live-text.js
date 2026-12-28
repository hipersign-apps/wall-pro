// 28 Dec 2026: the Queue Pro live guide's words in English, Arabic and Simplified Chinese. Button names are Queue Pro's
// own labels in each language (console/queue/i18n-queue.js), so the lesson and the page say the same.
import { AR } from './live-text-ar.js';
import { ZH } from './live-text-zh.js';

const EN = {
  title: 'Live guide', voice: 'Voice', back: 'User guide',
  rooms: { counter: 'At a counter', reception: 'At the reception', office: 'Manager\'s office' },
  branch: 'Guide · Clinic', dev: { kiosk: 'Guide · Kiosk', tv: 'Guide · Waiting room TV', display: 'Guide · Counter 1 display' },
  names: ['Guide visitor A', 'Guide visitor B', 'Guide visitor C'], visitor: 'Guide · Maria', ticker: 'Welcome! Flu shots today at the pharmacy.',
  room: 'WAITING ROOM', counterWord: 'Counter',
  views: { wide: 'The waiting room', tv: 'The TV', kiosk: 'The kiosk', counter: 'Counter 1', desk: 'At the desk' },
  userLogin: 'guide.staff',
  pick: 'Choose a lesson', lessonN: 'Lesson {n}', minutes: '{m} min', start: 'Start the lesson', again: 'Do it again', next: 'Next lesson', all: 'All lessons',
  showMe: 'Show me', letMe: 'Let me try', repeat: 'Say it again', gotIt: 'Next', tryTip: 'Go ahead: the orange frame shows where. Press “Show me” if you get stuck.',
  safe: 'Lessons use the guide\'s own practice branch (🧪 Guide · Clinic) with simulated visitors, and its own kiosk, TV and counter display. Your branches are not touched; “Tidy up” removes the guide\'s branch and screens. Sign in to the console as an administrator first.',
  wellDone: 'Well done!', tidy: 'Tidy up (remove the guide\'s branch and screens)', tidied: 'Done: the guide\'s practice branch and its kiosk, TV and counter display are removed.',
  sceneTag: '{room} · the kiosk, TV and display update live',
  cert: 'Certificate: {n} of {of} lessons done.', certGet: '🎓 Get your certificate', certName: 'Your name, as it should appear', certMake: 'Make the certificate', certPrint: 'Print or save as PDF', certClose: 'Close',
  certTitle: 'Certificate of completion', certLine: 'has completed all {n} lessons of the', certCourse: 'Hipersign Queue Pro live guide',
  certSkills: 'Calling visitors · serving · call again and no-show · hold · calling out of order · tickets at the reception · changing a ticket · appointments · counting people · search · opening counters · questions · the TV\'s moving line · alerts · smart order · reports', certDate: 'Date',
  gate: { title: 'Sign in to the console first', text: 'The live guide works on your own Queue Pro server. Sign in as an administrator, then open the live guide again (Help → Live guide).', errTitle: 'The lesson could not start', btn: 'Open the console' },
  common: {},
  lessons: {
    call: {
      title: 'Call the next visitor', min: 2,
      intro: 'This is the waiting room. Visitors wait on the seats and watch the TV. You work at counter 1: below is Queue Pro\'s counter page.',
      steps: {
        next: { short: 'Who is next', say: 'The page shows who is next in line for your counter, and how long they have waited. Press Next.', bubble: 'Next in line' },
        call: { short: 'Press Call next', say: 'Press “Call next”, or the N key.', bubble: 'Press “Call next”' },
        watch: { short: 'Watch the TV', say: 'The TV shows the number and where to go, and says it out loud. The visitor\'s phone rings too.' },
      },
      done: 'Call next always calls the visitor Queue Pro put first, by the rules of smart order.',
      quiz: { q: 'What happens when you press Call next?', a: ['The TV shows and says the number', 'The kiosk prints a ticket', 'The counter closes'], right: 0, yes: 'Right. And the visitor\'s phone rings.', no: 'Not quite. The TV shows and says the number.' },
    },
    serve: {
      title: 'Start and finish', min: 2,
      intro: 'You have called a visitor. Press Start when they sit down and Finish at the end: this is how waiting and service times are measured.',
      steps: {
        start: { short: 'Press Start', say: 'The visitor has sat down. Press “Start”.', bubble: 'Press “Start”' },
        finish: { short: 'Press Finish', say: 'The visit is over. Press “Finish”. On a journey, Finish sends the visitor on to the next step.', bubble: 'Press “Finish”' },
      },
      done: '“Finish and call next” does both at once. The keys are S to start and F to finish.',
      quiz: { q: 'Why press Start and Finish?', a: ['To measure waiting and service times', 'To print a receipt', 'To open the counter'], right: 0, yes: 'Right.', no: 'Not quite. They measure the times.' },
    },
    noshow: {
      title: 'Call again, then no-show', min: 2,
      intro: 'You called a visitor, but nobody came. Call again once; if they still do not come, mark them as a no-show.',
      steps: {
        recall: { short: 'Press Call again', say: 'Press “Call again”, or R.', bubble: 'Press “Call again”' },
        watch: { short: 'Watch the TV', say: 'The TV calls the number once more.' },
        noshow: { short: 'Press No-show', say: 'Still nobody? Press “No-show”, or X.', bubble: 'Press “No-show”' },
      },
      done: 'If the visitor comes after all, the reception can put them back in the queue.',
      quiz: { q: 'A no-show visitor arrives late. Who can help?', a: ['The reception puts them back in the queue', 'Nobody', 'Only the administrator'], right: 0, yes: 'Right.', no: 'Not quite. The reception can put them back.' },
    },
    hold: {
      title: 'Put a visitor on hold', min: 2,
      intro: 'The visitor must fetch a document. Put them on hold, serve others, and take them up again when they are back.',
      steps: {
        hold: { short: 'Press Put on hold', say: 'Press “Put on hold”.', bubble: 'Press “Put on hold”' },
        list: { short: 'The hold list', say: 'The visitor is under On hold, with the same number. Press Next.', bubble: 'On hold' },
        back: { short: 'Press Call back', say: 'They are back. Press “Call back”.', bubble: 'Press “Call back”' },
      },
      done: 'A visitor on hold keeps their number and does not lose their place.',
      quiz: { q: 'What does Put on hold keep?', a: ['The visitor\'s number', 'The counter closed', 'Nothing'], right: 0, yes: 'Right.', no: 'Not quite. The number is kept.' },
    },
    pick: {
      title: 'Call someone out of order', min: 2,
      intro: 'Each visitor in the list on the right has a reason for their place. You can call a visitor out of order, for example someone you see at the desk.',
      steps: {
        why: { short: 'Open a visitor', say: 'Under “Who comes next, and why”, open the second visitor to see their points.', bubble: 'Open a visitor' },
        pick: { short: 'Press Call this one', say: 'Press “Call this one”.', bubble: 'Press “Call this one”' },
        watch: { short: 'Watch the TV', say: 'The TV calls this visitor\'s number.' },
      },
      done: 'The points show why each visitor is where they are, so you can explain it to anyone who asks.',
      quiz: { q: 'What do the points under a visitor show?', a: ['Why they are in that place', 'Their phone number', 'How much they paid'], right: 0, yes: 'Right.', no: 'Not quite. They show the reason for the place.' },
    },
    add: {
      title: 'Give a ticket at the reception', min: 3,
      intro: 'Someone cannot use the kiosk or a phone. The reception gives them a ticket, with their name and priority.',
      steps: {
        open: { short: 'Press Add a visitor', say: 'Press “Add a visitor”.', bubble: 'Press “Add a visitor”' },
        name: { short: 'Type the name', say: 'Type the visitor\'s name.', bubble: 'Type the name' },
        prio: { short: 'Choose the priority', say: 'For the priority, choose “Senior or pregnant”.', bubble: 'Choose the priority' },
        give: { short: 'Press Give a ticket', say: 'Press “Give a ticket”. The visitor joins the queue.', bubble: 'Press “Give a ticket”' },
      },
      done: 'Only staff can give VIP and urgent tickets; a kiosk or a phone cannot choose them.',
      quiz: { q: 'Who can give an urgent ticket?', a: ['Only staff', 'The kiosk', 'The visitor\'s phone'], right: 0, yes: 'Right.', no: 'Not quite. Only staff.' },
    },
    change: {
      title: 'Change a visitor\'s ticket', min: 2,
      intro: 'A waiting visitor needs accessible service. The reception changes their ticket without a new number.',
      steps: {
        open: { short: 'Press Change', say: 'Press “Change” on a waiting visitor.', bubble: 'Press “Change”' },
        prio: { short: 'Choose the priority', say: 'For the priority, choose “Accessible service”.', bubble: 'Choose the priority' },
        save: { short: 'Press Save changes', say: 'Press “Save changes”.', bubble: 'Press “Save changes”' },
      },
      done: 'The same window moves a visitor to the front, to another service, or out of the queue.',
      quiz: { q: 'Does changing the priority give a new number?', a: ['No, the number stays', 'Yes, always', 'Only for VIPs'], right: 0, yes: 'Right.', no: 'Not quite. The number stays.' },
    },
    checkin: {
      title: 'Check in an appointment', min: 2,
      intro: 'A visitor with an appointment has arrived. Check them in: they join the queue with extra points.',
      steps: {
        list: { short: 'Appointments arriving', say: 'On the right are today\'s appointments. Press Next.', bubble: 'Appointments arriving' },
        chk: { short: 'Press Check in', say: 'Press “Check in” on the first one.', bubble: 'Press “Check in”' },
      },
      done: 'Visitors can also check in themselves at the kiosk with their four-digit code.',
      quiz: { q: 'What does a checked-in appointment get?', a: ['Extra points in the queue', 'A free counter', 'Nothing'], right: 0, yes: 'Right.', no: 'Not quite. Extra points.' },
    },
    occupancy: {
      title: 'Count the people inside', min: 1,
      intro: 'Queue Pro counts how many people are inside, against the most allowed. Staff can correct it by hand.',
      steps: {
        plus: { short: 'Press + 1', say: 'A visitor came in without a ticket. Press “+ 1”.', bubble: 'Press “+ 1”' },
        see: { short: 'The count', say: 'The count went up. Door sensors can also count. Press Next.', bubble: 'People inside' },
      },
      done: 'The most people allowed inside is set in Setup.',
      quiz: { q: 'What else can count the people inside?', a: ['Door sensors', 'The TV', 'The printer'], right: 0, yes: 'Right.', no: 'Not quite. Door sensors.' },
    },
    search: {
      title: 'Find a visitor', min: 1,
      intro: 'A visitor asks how long they still have to wait. Find their ticket.',
      steps: {
        type: { short: 'Type the number', say: 'In the search box, type the start of their number.', bubble: 'Type the number' },
        found: { short: 'The ticket', say: 'Their ticket, with the service and how long they have waited. Press Next.', bubble: 'Found' },
      },
      done: 'You can also search by name or service.',
      quiz: { q: 'What can you search by?', a: ['Number, name or service', 'Only the number', 'Only the date'], right: 0, yes: 'Right.', no: 'Not quite. Number, name or service.' },
    },
    open: {
      title: 'Open another counter', min: 2,
      intro: 'The queue is growing. Open another counter: it starts calling at once.',
      steps: {
        open: { short: 'Switch it on', say: 'Under Counters, switch on the closed counter.', bubble: 'Switch on the counter' },
        see: { short: 'The counters', say: 'The counter is open. Suggestions tell you when to do this. Press Next.', bubble: 'Counters' },
      },
      done: 'The licence counts counters open at the same time. Practice branches are free.',
      quiz: { q: 'What does a closed counter do?', a: ['It calls nobody', 'It calls only VIPs', 'It prints tickets'], right: 0, yes: 'Right.', no: 'Not quite. It calls nobody.' },
    },
    ask: {
      title: 'Ask about your queue', min: 1,
      intro: 'Ask a question about the queue in your own words. The answer comes from your own data; nothing is sent outside.',
      steps: {
        ask: { short: 'Choose a question', say: 'Press one of the ready questions, for example “Who has waited longest?”.', bubble: 'Press a question' },
        answer: { short: 'The answer', say: 'Here is the answer. Press Next.', bubble: 'The answer' },
      },
      done: 'You can also type your own question in the box.',
      quiz: { q: 'Where does the answer come from?', a: ['Your own queue data', 'The internet', 'Another branch'], right: 0, yes: 'Right.', no: 'Not quite. From your own data.' },
    },
    ticker: {
      title: 'A moving line on the TV', min: 2,
      intro: 'The TV can show a moving line at the bottom, in each language: news for the people waiting.',
      steps: {
        text: { short: 'Type the line', say: 'Under “Moving line at the bottom”, type a line in your language.', bubble: 'Type the line' },
        save: { short: 'Press Save', say: 'Press “Save”.', bubble: 'Press “Save”' },
        watch: { short: 'Watch the TV', say: 'The line moves across the bottom of the TV.' },
      },
      done: 'Pictures and videos for the TV are added on the same page.',
      quiz: { q: 'Where does the moving line show?', a: ['At the bottom of the TV', 'On the kiosk only', 'On the visitor\'s receipt'], right: 0, yes: 'Right.', no: 'Not quite. At the bottom of the TV.' },
    },
    alert: {
      title: 'Show an alert on every TV', min: 2,
      intro: 'Something happened. An alert shows a message on every TV and phone of the branch at once. It works even when the licence has ended.',
      steps: {
        open: { short: 'Press Alert', say: 'At the top, press “Alert”.', bubble: 'Press “Alert”' },
        pick: { short: 'Choose a message', say: 'Choose “The system is paused for a few minutes”.', bubble: 'Choose a message' },
        watch: { short: 'Watch the TV', say: 'The TV shows the alert, over everything else.' },
        end: { short: 'End the alert', say: 'Press “Alert” again to end it.', bubble: 'Press “Alert” again' },
      },
      done: 'There is also “Please leave the building calmly”, or your own words.',
      quiz: { q: 'Does an alert work after the licence ends?', a: ['Yes, safety first', 'No', 'Only on weekdays'], right: 0, yes: 'Right.', no: 'Not quite. It always works.' },
    },
    rules: {
      title: 'Change a smart order rule', min: 2,
      intro: 'Smart order gives each waiting visitor points; the most points goes first. Change how much VIPs are moved up.',
      steps: {
        vip: { short: 'Move the VIP slider', say: 'Move the VIP slider to the right, to about 30 points.', bubble: 'Move the VIP slider' },
        order: { short: 'The order now', say: 'On the right, the order changes at once. Press Next.', bubble: 'Order right now' },
      },
      done: '“Back to standard rules” puts every slider back.',
      quiz: { q: 'Who goes first in smart order?', a: ['The visitor with the most points', 'The youngest visitor', 'Whoever came last'], right: 0, yes: 'Right.', no: 'Not quite. The most points.' },
    },
    reports: {
      title: 'Read the reports', min: 2,
      intro: 'Reports show waiting, service, staff and ratings.',
      steps: {
        nav: { short: 'Open Reports', say: 'In the menu, open “Reports”.', bubble: 'Open “Reports”' },
        kpi: { short: 'The totals', say: 'Visitors, average wait, average service, no-shows, rating and the forecast error. Press Next.', bubble: 'The totals' },
        staff: { short: 'Staff', say: 'Each member of staff: served, service time and rating. Press Next.', bubble: 'Staff' },
      },
      done: 'Export CSV gives you the report as a spreadsheet file.',
      quiz: { q: 'How do you get the report as a spreadsheet?', a: ['Export CSV', 'Print the TV', 'Ask the kiosk'], right: 0, yes: 'Right.', no: 'Not quite. Export CSV.' },
    },
  },
};
const merge = X => { const o = Object.assign({}, EN, X, { lessons: {} }); for (const [k, l] of Object.entries(EN.lessons)) { const x = (X.lessons || {})[k] || {}; o.lessons[k] = Object.assign({}, l, x, { steps: Object.assign({}, l.steps, x.steps), quiz: Object.assign({}, l.quiz, x.quiz) }); } return o; };   // min and the right answer come from the English
export const TEXT = { en: EN, ar: merge(AR), zh: merge(ZH) };
