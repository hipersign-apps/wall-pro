// 28 Dec 2026: the Way Pro live guide's words in English, Arabic and Simplified Chinese. Button names are Way Pro's own
// labels in each language (console/way/admin-text.js and text.js), so the lesson and the page say the same.
import { AR } from './live-text-ar.js';
import { ZH } from './live-text-zh.js';

const EN = {
  title: 'Live guide', voice: 'Voice', back: 'User guide',
  rooms: { kiosk: 'At the kiosk', desk: 'At the map desk', control: 'In the control room' },
  venue: 'Guide · Lumen Mall', tours: ['Family day out', 'New in the mall'], kioskName: 'Guide · Kiosk', firstNote: 'The guide\'s venue', note: 'Guide · weekend offers',
  findWord: 'cinema', newPlace: 'Guide · Toy Planet', word: 'repair', offer: 'Guide · Two scoops for one', notice: 'Guide · Food court on Level 2 opens at 11:00 today.',
  shops: ['FreshBasket', 'Volt Electronics', 'Casa Linen', 'Orchid Beauty', 'Nova Sport'], level1: 'Level 1',
  views: { wide: 'The mall', kiosk: 'The kiosk', phone: 'The phone', shops: 'The shops', desk: 'At the desk' },
  pick: 'Choose a lesson', lessonN: 'Lesson {n}', minutes: '{m} min', start: 'Start the lesson', again: 'Do it again', next: 'Next lesson', all: 'All lessons',
  showMe: 'Show me', letMe: 'Let me try', repeat: 'Say it again', gotIt: 'Next', tryTip: 'Go ahead: the orange frame shows where. Press “Show me” if you get stuck.',
  safe: 'Lessons use the guide\'s own venue (🧪 Guide · Lumen Mall, a ready-made sample) and its own kiosk. Your venues and kiosks are not touched; “Tidy up” removes the guide\'s venue and kiosk. Sign in to the console as an administrator first.',
  wellDone: 'Well done!', tidy: 'Tidy up (remove the guide\'s venue and kiosk)', tidied: 'Done: the guide\'s venue and its kiosk are removed.',
  sceneTag: '{room} · the kiosk and the phone are live',
  cert: 'Certificate: {n} of {of} lessons done.', certGet: '🎓 Get your certificate', certName: 'Your name, as it should appear', certMake: 'Make the certificate', certPrint: 'Print or save as PDF', certClose: 'Close',
  certTitle: 'Certificate of completion', certLine: 'has completed all {n} lessons of the', certCourse: 'Hipersign Way Pro live guide',
  certSkills: 'Finding a place · the nearest service · step-free routes · languages · tours · new places · search words · testing a route · the live list · publishing · notices · closing a lift · evacuation · insights · versions', certDate: 'Date',
  gate: { title: 'Sign in to the console first', text: 'The live guide works on your own Way Pro server. Sign in as an administrator, then open the live guide again (Help → Live guide).', errTitle: 'The lesson could not start', btn: 'Open the console' },
  common: {},
  lessons: {
    find: {
      title: 'Find a place', min: 2,
      intro: 'This is a shopping mall. Below is the real kiosk page of the guide\'s own kiosk. You are a visitor looking for the cinema.',
      steps: {
        touch: { short: 'Touch the kiosk', say: 'The kiosk is waiting for a visitor. Touch it anywhere.', bubble: 'Touch anywhere' },
        search: { short: 'Search', say: 'In the search box, type “cinema”.', bubble: 'Type “cinema”' },
        pick: { short: 'Choose the cinema', say: 'Touch Lumen Cinema in the results.', bubble: 'Touch Lumen Cinema' },
        go: { short: 'Show me the way', say: 'The cinema\'s page shows the floor, the walk and the hours. Touch “Show me the way”.', bubble: 'Touch “Show me the way”' },
        steps: { short: 'The steps', say: 'The route is on the map, with the lift to take, and the steps are written out below. Press Next.', bubble: 'The steps' },
      },
      done: 'Visitors also find a place by a search word, such as “movie”, or by a person\'s name.',
      quiz: { q: 'What can a visitor type to find a place?', a: ['Its name, a word or a person', 'Only its number', 'Only the floor'], right: 0, yes: 'Right.', no: 'Not quite. A name, a word or a person.' },
    },
    nearest: {
      title: 'The nearest toilets', min: 1,
      intro: 'Toilets, ATM, prayer room and lift are one touch away, with the walking time.',
      steps: {
        touch: { short: 'Touch the kiosk', say: 'Touch the kiosk anywhere.', bubble: 'Touch anywhere' },
        wc: { short: 'Touch Toilets', say: 'Under “Nearest to you”, touch Toilets.', bubble: 'Touch Toilets' },
        route: { short: 'The way', say: 'The kiosk chose the nearest toilets and shows the way. Press Next.', bubble: 'The way' },
      },
      done: 'Mark a place as an everyday service in Places and it appears under “Nearest to you”.',
      quiz: { q: 'Which toilets does the kiosk show?', a: ['The nearest ones', 'The ones on the top floor', 'All of them'], right: 0, yes: 'Right.', no: 'Not quite. The nearest ones.' },
    },
    stepfree: {
      title: 'A step-free route', min: 2,
      intro: 'A visitor in a wheelchair, or with a pushchair, needs a way without stairs or escalators.',
      steps: {
        touch: { short: 'Touch the kiosk', say: 'Touch the kiosk anywhere.', bubble: 'Touch anywhere' },
        pick: { short: 'Choose Pulse Gym', say: 'In the list, touch Pulse Gym, on Level 2.', bubble: 'Touch Pulse Gym' },
        free: { short: 'Step-free route', say: 'Touch “Step-free route”.', bubble: 'Touch “Step-free route”' },
        go: { short: 'Show me the way', say: 'Now touch “Show me the way”.', bubble: 'Touch “Show me the way”' },
        steps: { short: 'The lift', say: 'The route takes the lift, never the escalator. Press Next.', bubble: 'The steps' },
      },
      done: 'The wheelchair button at the bottom of the kiosk makes every route step-free.',
      quiz: { q: 'What does a step-free route avoid?', a: ['Stairs and escalators', 'Lifts', 'Shops'], right: 0, yes: 'Right.', no: 'Not quite. Stairs and escalators.' },
    },
    language: {
      title: 'Another language', min: 1,
      intro: 'Each visitor chooses their own language. The kiosk goes back to the first language for the next visitor.',
      steps: {
        touch: { short: 'Touch the kiosk', say: 'Touch the kiosk anywhere.', bubble: 'Touch anywhere' },
        lang: { short: 'Choose a language', say: 'At the bottom, touch another language.', bubble: 'Touch the language' },
        look: { short: 'Look', say: 'Everything is in that language now, the places too. Press Next.', bubble: 'In the other language' },
        back: { short: 'Back to yours', say: 'Touch your own language again.', bubble: 'Touch your language' },
      },
      done: 'The venue\'s languages, and the one it starts in, are set in Look.',
      quiz: { q: 'Where are the kiosk\'s languages set?', a: ['In Look', 'On the kiosk itself', 'In Insights'], right: 0, yes: 'Right.', no: 'Not quite. In Look.' },
    },
    tour: {
      title: 'Follow a tour', min: 2,
      intro: 'A tour leads a visitor from stop to stop.',
      steps: {
        touch: { short: 'Touch the kiosk', say: 'Touch the kiosk anywhere.', bubble: 'Touch anywhere' },
        tour: { short: 'Choose a tour', say: 'Under Tours, touch “Family day out”.', bubble: 'Touch the tour' },
        next: { short: 'Next stop', say: 'The way to the first stop is shown. Touch “Next stop”.', bubble: 'Touch “Next stop”' },
      },
      done: 'Tours are made in the Tours tab, with their stops in order.',
      quiz: { q: 'Where are tours made?', a: ['In the Tours tab', 'On the kiosk', 'In Settings'], right: 0, yes: 'Right.', no: 'Not quite. In the Tours tab.' },
    },
    newplace: {
      title: 'Add a new place', min: 2,
      intro: 'A new shop opens. Add it to the directory. Below are Way Pro\'s own pages, on the guide\'s venue.',
      steps: {
        tab: { short: 'Open Places', say: 'Open the Places tab.', bubble: 'Open “Places”' },
        new: { short: 'New place', say: 'Press “New place”.', bubble: 'Press “New place”' },
        name: { short: 'Type its name', say: 'Type its name in your language.', bubble: 'Type the name' },
      },
      done: 'Then draw its room on the map, or choose the room under “Which place is this?”.',
      quiz: { q: 'Is a new place on the kiosks at once?', a: ['No, after publishing', 'Yes, at once', 'Only tomorrow'], right: 0, yes: 'Right.', no: 'Not quite. After publishing.' },
    },
    words: {
      title: 'Add a search word', min: 2,
      intro: 'Visitors type “repair” and find nothing. Volt Electronics repairs phones: add the word to it.',
      steps: {
        pick: { short: 'Choose Volt', say: 'In the list, choose Volt Electronics.', bubble: 'Choose Volt Electronics' },
        kw: { short: 'Add the word', say: 'At the end of the search words, add “repair”.', bubble: 'Add “repair”' },
      },
      done: 'Insights → Searched but not found shows the words visitors typed with no result.',
      quiz: { q: 'Where do you see words visitors found nothing for?', a: ['Insights', 'Versions', 'Look'], right: 0, yes: 'Right.', no: 'Not quite. In Insights.' },
    },
    route: {
      title: 'Test a route', min: 2,
      intro: 'Before publishing, check that the cinema can be reached from the kiosk, step-free too.',
      steps: {
        tool: { short: 'Test a route', say: 'Choose the last drawing tool, “Test a route”.', bubble: 'Choose “Test a route”' },
        to: { short: 'To the cinema', say: 'Under To, choose Lumen Cinema.', bubble: 'Choose Lumen Cinema' },
        sf: { short: 'Step-free', say: 'Tick “Step-free”.', bubble: 'Tick “Step-free”' },
        v3: { short: '3D beside', say: 'Press “3D beside” to see the route in 3D.', bubble: 'Press “3D beside”' },
        words: { short: 'The steps', say: 'The distance, the walking time and the steps, as the kiosk will write them. Press Next.', bubble: 'The steps' },
      },
      done: 'Checks lists every place that cannot be reached.',
      quiz: { q: 'What does Checks list?', a: ['What is missing or cannot be reached', 'The visitors', 'The prices'], right: 0, yes: 'Right.', no: 'Not quite. What is missing or cannot be reached.' },
    },
    offer: {
      title: 'A line on the live list', min: 2,
      intro: 'Today\'s offers show on every kiosk. Add one for Gelato Corner.',
      steps: {
        new: { short: 'New line', say: 'Press “New line”.', bubble: 'Press “New line”' },
        text: { short: 'Type the offer', say: 'In your language, type the offer.', bubble: 'Type the offer' },
        place: { short: 'Leads to', say: 'Under “Leads to”, choose Gelato Corner.', bubble: 'Choose Gelato Corner' },
      },
      done: 'A line can show from and until a time, and lists can come from another system.',
      quiz: { q: 'What happens when a visitor touches a line?', a: ['The kiosk shows the way to the place', 'The line is deleted', 'Nothing'], right: 0, yes: 'Right.', no: 'Not quite. It shows the way.' },
    },
    publish: {
      title: 'Publish', min: 2,
      intro: 'Your changes are a draft. Publish them, and every kiosk gets them within seconds.',
      steps: {
        pub: { short: 'Press Publish', say: 'At the top, press “Publish”.', bubble: 'Press “Publish”' },
        note: { short: 'A note', say: 'Type a short note for the version list.', bubble: 'Type a note' },
        ok: { short: 'Publish', say: 'Press “Publish”.', bubble: 'Press “Publish”' },
        watch: { short: 'Watch the kiosk', say: 'The kiosk loads the new map when the visitor in front of it has finished.' },
      },
      done: 'Every publish is kept in Versions.',
      quiz: { q: 'When does a kiosk take the new map?', a: ['When the visitor in front of it has finished', 'At midnight', 'Never'], right: 0, yes: 'Right.', no: 'Not quite. When the visitor has finished.' },
    },
    notice: {
      title: 'A notice on every kiosk', min: 2,
      intro: 'Live control reaches the kiosks within seconds, without publishing. Put a notice on them.',
      steps: {
        open: { short: 'Live control', say: 'At the top, press “Live control”.', bubble: 'Press “Live control”' },
        text: { short: 'Type the notice', say: 'In your language, type the notice.', bubble: 'Type the notice' },
        apply: { short: 'Apply now', say: 'Press “Apply now”.', bubble: 'Press “Apply now”' },
        watch: { short: 'Watch the kiosk', say: 'The notice is on the kiosk within seconds.' },
      },
      done: 'Clear the notice the same way: empty it and apply.',
      quiz: { q: 'Does a notice need publishing?', a: ['No', 'Yes', 'Only at night'], right: 0, yes: 'Right.', no: 'Not quite. It needs no publishing.' },
    },
    lift: {
      title: 'Close a lift', min: 2,
      intro: 'Lift L1 is out of order. Close it: routes go round it.',
      steps: {
        open: { short: 'Live control', say: 'Press “Live control”.', bubble: 'Press “Live control”' },
        tick: { short: 'Tick Lift L1', say: 'Under “Closed lifts, stairs and escalators”, tick Lift L1.', bubble: 'Tick Lift L1' },
        apply: { short: 'Apply now', say: 'Press “Apply now”.', bubble: 'Press “Apply now”' },
        watch: { short: 'Watch the kiosk', say: 'Routes now take another lift or the escalator.' },
      },
      done: 'A closure can also run for a time only, such as tonight\'s maintenance.',
      quiz: { q: 'What do routes do with a closed lift?', a: ['Go round it', 'Use it anyway', 'Stop'], right: 0, yes: 'Right.', no: 'Not quite. They go round it.' },
    },
    evac: {
      title: 'Evacuation', min: 3,
      intro: 'In an emergency, every kiosk shows the way to the nearest exit, without lifts. It also works when the licence has ended.',
      steps: {
        open: { short: 'Live control', say: 'Press “Live control”.', bubble: 'Press “Live control”' },
        start: { short: 'Start evacuation', say: 'Press “Start evacuation”.', bubble: 'Press “Start evacuation”' },
        sure: { short: 'Confirm', say: 'Way Pro asks once more. Press “Start evacuation”.', bubble: 'Confirm' },
        watch: { short: 'Watch the kiosk', say: 'The kiosk shows the way out, in red.' },
        open2: { short: 'Live control', say: 'Now end it. Press “Live control” again.', bubble: 'Press “Live control”' },
        end: { short: 'End evacuation', say: 'Press “End evacuation”.', bubble: 'Press “End evacuation”' },
      },
      done: 'A fire panel can start and end evacuation by itself through its web address.',
      quiz: { q: 'Does evacuation work after the licence ends?', a: ['Yes, safety first', 'No', 'Only on weekdays'], right: 0, yes: 'Right.', no: 'Not quite. It always works.' },
    },
    insights: {
      title: 'Read the insights', min: 2,
      intro: 'Insights show what visitors looked for. Only counts are kept.',
      steps: {
        tab: { short: 'Open Insights', say: 'Open the Insights tab.', bubble: 'Open “Insights”' },
        kpi: { short: 'The totals', say: 'Visitors helped, routes shown, maps on phones and step-free routes. Press Next.', bubble: 'The totals' },
        places: { short: 'Most wanted', say: 'Where visitors go most. Press Next.', bubble: 'Most wanted places' },
      },
      done: 'CSV gives you the figures as a spreadsheet file.',
      quiz: { q: 'Does Way Pro keep visitors\' names?', a: ['No, only counts', 'Yes', 'Only phone numbers'], right: 0, yes: 'Right.', no: 'Not quite. Only counts.' },
    },
    restore: {
      title: 'Put a version back', min: 2,
      intro: 'Something went wrong after a publish. Put the earlier version back.',
      steps: {
        tab: { short: 'Open Versions', say: 'Open the Versions tab.', bubble: 'Open “Versions”' },
        back: { short: 'Put this version back', say: 'On an earlier version, press “Put this version back”.', bubble: 'Press “Put this version back”' },
        ok: { short: 'Confirm', say: 'Press “Put this version back” again.', bubble: 'Confirm' },
      },
      done: 'It is published as a new version, so this can be undone too.',
      quiz: { q: 'What does putting a version back make?', a: ['A new version', 'Nothing', 'A deleted venue'], right: 0, yes: 'Right.', no: 'Not quite. A new version.' },
    },
  },
};
const merge = X => { const o = Object.assign({}, EN, X, { lessons: {} }); for (const [k, l] of Object.entries(EN.lessons)) { const x = (X.lessons || {})[k] || {}; o.lessons[k] = Object.assign({}, l, x, { steps: Object.assign({}, l.steps, x.steps), quiz: Object.assign({}, l.quiz, x.quiz) }); } return o; };   // min and the right answer come from the English
export const TEXT = { en: EN, ar: merge(AR), zh: merge(ZH) };
