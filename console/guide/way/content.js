// Hipersign Way Pro user guide: the content (English). The same format as the Sign Pro guide (../content.js): each topic has
// id, title, lead, minutes, shots [{img, pins: [text per numbered mark], cap}], steps, tips, faq, more.
// The pictures come from tools/guide/way/capture_all.py; each shot's pins follow the order of its marks there.
window.GUIDE = [
{ group: 'Getting started', icon: '🚀', topics: [
  { id: 'welcome', title: 'Welcome to Way Pro', minutes: 2, flow: true,
    lead: 'Way Pro shows visitors the way: a touch kiosk with a 3D map of your building finds a shop, a doctor, a gate or a meeting room and draws the route there, floor by floor, and the visitor can take the route on their phone.',
    body: `<p>The <b>Way Pro server</b> (a Hipersign controller, or any PC or server running Way Pro) keeps your <b>venues</b>: each building with its floors, rooms and directory. You draw and change the map in <b>Way Pro's pages</b> in a browser, and <b>publish</b> it. Every kiosk and phone of that venue gets the new map within seconds.</p>
      <p>The <b>kiosk</b> is any touch screen with a browser: it opens one address and shows a pairing code. Visitors search a place or a word, touch it, and see the way, with the walking time and the steps written out. They need no app: a QR code on the kiosk or a sticker on the wall opens the same map on their phone.</p>`,
    shots: [{ img: 'kiosk-route', cap: 'A kiosk in Lumen Mall showing the way from the entrance to the cinema on Level 2.', pins: [] }],
    tips: [['💡', 'New here? Start with <a href="#quickstart">Your first map in 15 minutes</a>. It walks you through everything once, in order.'],
      ['🏬', 'Way Pro comes with <a href="#venues">twelve ready-made buildings</a> (a mall, a hospital, an airport and more). Start from the one closest to yours and change it.']] },
  { id: 'quickstart', title: 'Your first map in 15 minutes', minutes: 15, quick: true,
    lead: 'Five steps from a new Way Pro server to a kiosk showing visitors the way. Tick each step as you finish it.',
    steps: [
      ['Start a venue', 'In <b>Venues</b>, press <b>New venue</b> and choose the ready-made building closest to yours, or an empty floor with your own floor plan under it.', 'venues', '#venues'],
      ['Make the map yours', 'On the <b>Map</b>, rename the rooms and move them where they are. In <b>Places</b>, put in your own shops, departments or rooms, with their search words.', 'map', '#map'],
      ['Test a route', 'Choose <b>Test a route</b> on the map and check that every place can be reached from the kiosk, step-free too. <b>Checks</b> lists what is missing.', 'map-route', '#checks'],
      ['Publish', 'Press <b>Publish</b>. Until you do, visitors keep seeing the last published map.', 'publish', '#publish'],
      ['Pair the kiosk', 'On the kiosk, open <code>http://&lt;server&gt;:8080/way/kiosk</code>. In <b>Kiosk screens</b>, press <b>Pair a screen</b> and type the six digits it shows.', 'pair', '#kiosks']],
    tips: [['🎉', 'That is a working kiosk. Live lists, tours, phone maps, live closures and the figures all build on it.']] },
  { id: 'console', title: 'Way Pro in the console', minutes: 3,
    lead: 'Way Pro\'s pages open inside the Pro Suite console, beside the other Hipersign products, or on their own at /way.',
    shots: [{ img: 'console', cap: 'The console with Way Pro\'s venues open.', pins: [
      '<b>Product switcher.</b> Shows the Hipersign product you are in (Way Pro). On a controller that also runs Wall Pro, Sign Pro or others, you switch to them here.',
      '<b>Status.</b> What this server is and how it is doing.',
      '<b>? Help.</b> Ask a question in your own words, or open this guide.',
      '<b>Search.</b> Find any page by typing. Shortcut: <kbd>Ctrl</kbd> + <kbd>K</kbd>.',
      '<b>Language.</b> English, العربية (Arabic) or 简体中文 (Chinese). Each person chooses their own; Way Pro\'s pages follow it.',
      '<b>Your account.</b> Your name and role, Change password and Sign out.',
      '<b>Way Pro.</b> Way Pro\'s own pages: venues, kiosk screens and settings. The same pages open full screen at <code>/way</code>.'] }],
    tips: [['🖥️', 'The map editor needs room: on a small laptop, open <code>/way</code> on its own for the whole window.']] },
  { id: 'signin', title: 'Sign in, password and roles', minutes: 3,
    lead: 'Everyone who changes maps signs in with their own user name, so the version list shows who published what. Visitors never sign in.',
    shots: [{ img: 'signin', cap: 'The sign-in page.', pins: ['<b>User.</b> Your user name, given by your administrator.', '<b>Password.</b> Your password. The first time, choose your own.', '<b>Sign in.</b> Opens the console.', '<b>Forgot password?</b> Sends a link to choose a new password to your account\'s email address.'] }],
    steps: [
      ['Open the address', 'On the server itself open <code>http://localhost:8080</code>. From another PC open <code>http://&lt;server name or address&gt;:8080</code>. Chrome and Edge work best.'],
      ['Sign in', 'Type your user name and password and press <b>Sign in</b>. A new server starts with the user <b>admin</b> and the password <b>admin</b>.'],
      ['Choose your own password', 'The first time, you are asked for a new password (8 characters or more).']],
    more: `<h3>What each role can do</h3><table class="t"><tr><th>Role</th><th>Can do</th></tr>
      <tr><td><b>Operator</b></td><td>Look at every venue and use <b>Live control</b>: closures, closed places, the notice on the kiosks and evacuation.</td></tr>
      <tr><td><b>Editor</b></td><td>Everything an operator can, and change the map, the places, live lists and tours, publish, and pair kiosk screens.</td></tr>
      <tr><td><b>Administrator</b></td><td>Everything, including lists read from other systems, the public address, users and the licence.</td></tr></table>` },
  { id: 'venues', title: 'Venues and a new venue', minutes: 3,
    lead: 'A venue is one building or site with its own map, directory and kiosks: a mall, a hospital, a campus, an airport terminal.',
    shots: [{ img: 'venues', cap: 'The venues of this server.', pins: [
      '<b>Venues, Kiosk screens, Settings.</b> Way Pro\'s three main pages.',
      '<b>New venue.</b> Starts a new map.',
      '<b>A venue.</b> Its floors, places and screens, and which version is live. Touch it to open it.',
      '<b>Guide and language.</b> Opens this guide; the language of Way Pro\'s pages.'] },
      { img: 'new-venue', cap: 'Starting a new venue.', pins: [
      '<b>Empty floor.</b> Draw it yourself, or put your own floor plan under it and trace it.',
      '<b>From a venue file.</b> Opens a venue downloaded from another Way Pro server (Versions → Download the venue file).',
      '<b>A ready-made building.</b> Twelve samples: shopping mall, hospital, airport, corporate office, university, hotel, exhibition centre, museum, metro station, stadium, government centre and hypermarket. Each has floors, rooms, places, kiosks and live lists.'] }],
    tips: [['✏️', 'The names, shops, times and offers of the ready-made buildings are samples. Replace them with your own before you publish.']] }
]},
{ group: 'Draw the map', icon: '🗺️', topics: [
  { id: 'map', title: 'The map editor', minutes: 5,
    lead: 'The map is drawn floor by floor, seen from above. Way Pro builds the 3D map, the walkways and the routes from it by itself.',
    shots: [{ img: 'map', cap: 'The Ground floor of Lumen Mall in the map editor.', pins: [
      '<b>Drawing tools.</b> Select and move, rooms, lifts, stairs, escalators, ramps, kiosk positions, QR stickers, objects, walls, no-walk areas, openings, the floor outline and Test a route. Hold the mouse over a tool to see its name.',
      '<b>Floors.</b> Each floor of the venue, with its short sign (P, G, 1, 2). Touch one to draw on it.',
      '<b>Add a floor.</b> A new, empty floor above the others.',
      '<b>Checks.</b> "No problems found", or what to look at: a place not on the map, a room without a name, a place that cannot be reached.',
      '<b>Snap, Fit, 3D beside.</b> Snap keeps corners on a grid; Fit shows the whole floor; 3D beside shows the 3D map next to the drawing, changing as you draw.',
      '<b>The floor.</b> Its short sign (on the floor buttons of the kiosk), its name in each language, and what is outside the building (trees, a car park, a pool, aircraft). Move up, Move down, Copy this floor and Delete this floor.',
      '<b>Floor plan under the map.</b> Puts your own plan (PNG, JPG, WebP, SVG, PDF or DXF) under the drawing to trace it. Visitors never see it.',
      '<b>Undo, redo, saved.</b> Every change is saved by itself within a second. Undo and redo go back and forth through your changes.',
      '<b>Live control, Preview, Publish.</b> Changes reach the kiosks only when you publish.'] }],
    steps: [
      ['Choose the floor', 'Touch its button above the map.'],
      ['Move around', 'Drag empty space to move the map; scroll or pinch to zoom; <b>Fit</b> shows the whole floor again.'],
      ['Select something', 'With <b>Select and move</b>, click a room, a lift or a kiosk. Its settings open on the right. Drag it to move it; drag a corner to reshape it.']],
    tips: [['↩️', '<kbd>Ctrl</kbd> + <kbd>Z</kbd> undoes, <kbd>Ctrl</kbd> + <kbd>Y</kbd> redoes. Nothing reaches visitors until you publish.'],
      ['👥', 'If two people change the same venue at once, the second one is told and chooses: load the other\'s version or keep their own.']] },
  { id: 'drawing', title: 'Rooms, lifts and stairs', minutes: 6,
    lead: 'Rooms are the places visitors look for. Lifts, stairs, escalators and ramps join the floors, so routes can go up and down.',
    shots: [{ img: 'map-room', cap: 'Volt Electronics selected on the Ground floor.', pins: [
      '<b>Which place is this?</b> The place in the directory this room belongs to. Type a new name, or choose a place.',
      '<b>Category.</b> The place\'s category; it gives the room its colour and icon.',
      '<b>Edit this place.</b> Opens the place in Places: its names, search words, hours and picture.',
      '<b>What it looks like inside.</b> Shop, restaurant, display tables, shelves, offices, beds, seats, toilets, parking bays and more. The 3D map fills the room with it.',
      '<b>This is a way out of the building.</b> Mark the exits: evacuation shows the way to the nearest one.',
      '<b>Door.</b> Drag the orange mark along the walls to where the door is, or let Way Pro choose it by itself. Routes go in and out through the door.',
      '<b>Straighten, turn, duplicate, delete.</b> Straighten the walls makes the corners square; Turn 15° turns the room; Duplicate makes a copy beside it.'] }],
    steps: [
      ['Draw a room', 'Choose <b>Room, as a rectangle</b> and drag from corner to corner, or <b>Room, point by point</b> and click each corner (click the first corner again, press <kbd>Enter</kbd> or double-click to finish).'],
      ['Name it', 'Under <b>Which place is this?</b>, type its name or choose a place from the directory.'],
      ['Add the lifts and stairs', 'Choose <b>Lift</b>, <b>Stairs</b>, <b>Escalator</b> or <b>Ramp</b> and click where it stands. Give it the same sign on every floor (L1, S2): the same sign joins the floors. For an escalator, choose up only or down only.'],
      ['Place the kiosks', 'Choose <b>Kiosk position</b> and click where the kiosk stands, then drag the blue dot so the arrow shows where the visitor looks. Routes start there and the kiosk\'s map turns that way.']],
    more: `<h3>The other tools</h3><table class="t"><tr><th>Tool</th><th>What it is for</th></tr>
      <tr><td><b>Trace a room from the plan</b></td><td>Click inside a room of your floor plan; Way Pro draws its walls.</td></tr>
      <tr><td><b>QR sticker point</b></td><td>Where a QR sticker hangs on the wall. A phone that scans it starts there.</td></tr>
      <tr><td><b>Object</b></td><td>A fountain, tree, bench, sofa, stall, gates, a car or an aircraft, for the 3D map.</td></tr>
      <tr><td><b>Wall</b></td><td>A wall that is not part of a room. Routes go round it.</td></tr>
      <tr><td><b>No-walk area</b></td><td>Where people cannot walk, such as a garden or a void.</td></tr>
      <tr><td><b>Opening in the floor</b></td><td>An atrium or a void above the floor below.</td></tr>
      <tr><td><b>Floor outline</b></td><td>The edge of the floor. The walkway is everything inside it that is not a room.</td></tr></table>`,
    tips: [['🧩', 'Select several rooms (hold <kbd>Shift</kbd>) and <b>Join into one room</b> joins rooms that touch.']] },
  { id: 'floorplan', title: 'Draw from your floor plan', minutes: 5,
    lead: 'The fastest way to a true map: put the architect\'s plan under the drawing, set its scale, and let Way Pro find the rooms.',
    steps: [
      ['Add the plan', 'On the map, under <b>Floor plan under the map</b>, press <b>Add a floor plan</b> and choose the file: PNG, JPG, WebP, SVG, PDF or DXF.'],
      ['Set the scale', 'Choose <b>Set the scale</b>, drag along a wall or door you know the length of, and type how long it is in metres. A DXF drawing has its own scale; check it with one known wall.'],
      ['Turn and move it', 'Use <b>Turn 90°</b> and <b>Move the plan by dragging</b> until it lies under the floor. <b>Strength</b> makes it lighter or darker.'],
      ['Find the rooms', 'Press <b>Find the rooms by itself</b>, then <b>Find rooms</b>. Way Pro looks for closed rooms in the plan and draws them. If it finds none, try a wider door gap or a different wall darkness.'],
      ['Check and name them', 'Check the result: furniture and thin lines can make extra rooms. Undo takes all the found rooms away again. Then name each room.']],
    tips: [['🔒', 'The floor plan helps you draw and is never shown to visitors.'], ['🪄', 'For one room at a time, choose <b>Trace a room from the plan</b> and click inside it.']] },
  { id: 'checks', title: 'Test a route and checks', minutes: 3,
    lead: 'Before you publish, try the way from each kiosk, and let Way Pro list what it cannot do yet.',
    shots: [{ img: 'map-route', cap: 'Testing the route from Kiosk 1 to Lumen Cinema, with the 3D map beside.', pins: [
      '<b>Test a route.</b> The last drawing tool.',
      '<b>From.</b> A kiosk position or a QR sticker point.',
      '<b>To.</b> Any place, or <b>Way out</b> to see the evacuation route. You can also click a room.',
      '<b>Step-free.</b> The way without stairs and escalators, for wheelchairs and pushchairs.',
      '<b>3D beside.</b> The same route on the 3D map. Under the choices: the distance, the walking time and the steps as the kiosk will write them.'] }],
    more: `<h3>What Checks looks for</h3><p>A floor without an outline; a place in the directory that is not on the map; a room without a place; a name missing in one of the venue's languages; a lift or stairs on one floor only, which leads nowhere; a kiosk position that is not on a walkway; a place that cannot be reached from a kiosk, or has no step-free route; no room marked as a way out, so evacuation cannot show a route.</p>`,
    tips: [['✅', 'The Publish window shows the checks again, so nothing is published by mistake with a place visitors cannot reach.']] }
]},
{ group: 'The directory', icon: '📇', topics: [
  { id: 'places', title: 'Places', minutes: 5,
    lead: 'Places are what visitors search: shops, restaurants, departments, doctors, gates, meeting rooms, toilets. One place can have rooms on several floors.',
    shots: [{ img: 'places', cap: 'Volt Electronics in the directory.', pins: [
      '<b>Search.</b> Finds a place in the list.',
      '<b>New place.</b> Adds a place to the directory. Then draw or choose its room on the map.',
      '<b>Categories.</b> The groups visitors can choose, with their colours and icons.',
      '<b>CSV.</b> Download the directory as a spreadsheet file, or Import CSV to add and update many places at once.',
      '<b>A place.</b> Its category and the floors it is on.',
      '<b>Name in each language.</b> The name visitors see, in each language of the venue.',
      '<b>Category.</b> Shops, food and drink, services and so on.',
      '<b>Search words.</b> What visitors may type, such as "phone laptop headphones". They find the place by these words too, in any order.',
      '<b>Everyday, featured, hidden.</b> Everyday service (toilets, ATM): a small icon on the map, offered as "nearest". Show it higher in search. Hide it from the directory.',
      '<b>Description.</b> A few words in each language, shown on the place\'s page on the kiosk.',
      '<b>Hours, phone, number.</b> Opening hours, such as 10:00-22:00 (or different on each day); the kiosk says "Open now". The phone number. Its number in your own system, for live lists.',
      '<b>Picture.</b> A logo or a photo of the place.',
      '<b>People here.</b> Doctors or staff who work here, with their role. Visitors find the place by a person\'s name.'] }],
    tips: [['🔎', 'Use <b>Insights → Searched but not found</b> to see what visitors typed and did not find, and add those words to a place.']] },
  { id: 'categories', title: 'Categories and CSV', minutes: 3,
    lead: 'Categories group the places on the kiosk and colour the rooms on the map. CSV moves a whole directory in and out.',
    shots: [{ img: 'categories', cap: 'The categories of Lumen Mall.', pins: [
      '<b>Colour.</b> The colour of the category\'s rooms on the map and of its icon.',
      '<b>Name in each language.</b> The name of the button on the kiosk.',
      '<b>Icon.</b> The icon of the category.',
      '<b>Delete.</b> Its places stay, without a category.'] }],
    more: `<h3>The CSV columns</h3><p><code>id, category, name_en, name_ar, name_zh, search_words, hours, phone, description_en</code>. A row with a known <code>id</code> updates that place; a row without one adds a new place. Download the CSV first to see the exact format, change it in Excel, and import it again.</p>` },
  { id: 'list', title: 'The live list', minutes: 4,
    lead: 'What is on today: offers, doctors on duty, departures, meetings. It shows on the kiosk, and a touch leads to the place.',
    shots: [{ img: 'list', cap: 'The live list of Lumen Mall: today\'s offers.', pins: [
      '<b>Heading on the kiosk.</b> In each language, such as "Today\'s offers" or "Doctors today".',
      '<b>When.</b> Free text: "Till 22:00", "12:00–15:00", "All day".',
      '<b>Leads to.</b> The place a touch on the line shows the way to.',
      '<b>Text.</b> The line, in each language.',
      '<b>Show from, until.</b> A line can appear and disappear by itself, for an offer of one weekend.',
      '<b>New line.</b> Adds a line.',
      '<b>From another system.</b> Way Pro reads a web address (JSON, CSV or a shared Google Sheet) every few minutes and keeps the list up to date: flights, doctors, meetings. With Book Pro on the same server, today\'s meetings can come from Book Pro.'] }],
    tips: [['⚡', 'Lines read from another system reach the kiosks by themselves. Lines you type are published with the map.']] },
  { id: 'tours', title: 'Tours', minutes: 2,
    lead: 'A tour leads a visitor from stop to stop: a museum trail, a new-student tour, a family day out.',
    shots: [{ img: 'tours', cap: 'Two tours of Lumen Mall.', pins: [
      '<b>New tour.</b> Adds a tour.',
      '<b>A tour.</b> Its name in each language.',
      '<b>Stops.</b> The places, in the order the visitor walks them.',
      '<b>Move, remove a stop.</b> The arrow moves a stop up; the bin removes it.',
      '<b>Add a stop.</b> Adds a place at the end. On the kiosk, tours are under <b>Tours</b> on the start page, and the kiosk shows the way to each stop in turn.'] }] }
]},
{ group: 'Publish and run', icon: '📢', topics: [
  { id: 'publish', title: 'Preview and publish', minutes: 3,
    lead: 'Your changes are saved as a draft. Visitors see them only when you publish; Preview shows them first.',
    shots: [{ img: 'preview', cap: 'Preview: the kiosk as visitors will see it.', pins: [
      '<b>Screen shape.</b> The whole window, a landscape kiosk, a portrait kiosk or a phone.',
      '<b>Close.</b> Back to the editor.',
      '<b>The kiosk.</b> The draft as it will look, working: search, touch and see the routes.'] },
      { img: 'publish', cap: 'Publishing to the kiosks.', pins: [
      '<b>Note.</b> A few words for the version list, such as "Weekend offers". The checks are shown above it.',
      '<b>Publish.</b> Every kiosk and phone of this venue gets the new map within seconds. A kiosk waits until the visitor in front of it has finished.'] }],
    tips: [['🕘', 'Every publish is kept. <a href="#versions">Versions</a> puts an earlier one back in one click.']] },
  { id: 'control', title: 'Live control and evacuation', minutes: 4,
    lead: 'Closures, closed places, a notice and evacuation reach the kiosks within seconds, without publishing. Operators can use it too.',
    shots: [{ img: 'control', cap: 'Live control of Lumen Mall, with Lift L1 being closed.', pins: [
      '<b>Start evacuation.</b> Every kiosk of the venue shows the way to the nearest exit, without lifts, until you end it.',
      '<b>Notice on the kiosks.</b> A line on every kiosk, in each language, such as "Level 2 food court opens at 11:00 today".',
      '<b>Closed lifts, stairs and escalators.</b> Routes go round them.',
      '<b>Closed from, until.</b> Leave empty for now; or close it for a time, such as tonight\'s maintenance.',
      '<b>Places closed today.</b> The kiosk says the place is closed today.',
      '<b>Apply now.</b> Sends it to the kiosks.'] }],
    more: `<h3>Evacuation from the fire panel</h3><p>A fire panel or building system can start and end evacuation by itself by calling <code>/api/way/evac/&lt;venue&gt;/on?key=&lt;API key&gt;</code> and <code>…/off?key=…</code>. The address is shown in Live control. Evacuation works even when the licence has ended: safety first.</p>`,
    tips: [['⚠️', 'Evacuation supports the building\'s fire plan and does not replace fire alarms or exit signs. Have it approved by the fire authority.'], ['🚪', 'Evacuation needs at least one room marked <b>This is a way out of the building</b> on each floor.']] }
]},
{ group: 'Kiosks and phones', icon: '🖐️', topics: [
  { id: 'kiosks', title: 'Kiosk screens', minutes: 4,
    lead: 'A kiosk is any touch screen with a browser. It is paired with a six-digit code, like a TV, and keeps the map so it works with no network.',
    shots: [{ img: 'kiosks', cap: 'The kiosks of Lumen Mall and the kiosk positions on its map.', pins: [
      '<b>Pair a screen.</b> Connects a new kiosk with the six digits it shows.',
      '<b>A kiosk screen.</b> Its name, screen size, address and whether it is online.',
      '<b>Edit, reload, remove.</b> Edit changes its name, venue and position. Reload makes it load the page again. Remove unpairs it: it shows a pairing code again.',
      '<b>Positions on the map.</b> Where kiosks stand, from the map. Preview shows the kiosk at that spot; Show on the map selects it.',
      '<b>Print QR stickers.</b> One sticker for each position: a phone that scans it opens the map at that spot.',
      '<b>Add on the map.</b> Opens the map to add a kiosk position or a QR sticker point.'] },
      { img: 'pair', cap: 'Pairing a kiosk.', pins: [
      '<b>Address.</b> Open it on the kiosk in a full-screen browser (kiosk mode), or as a web page in Sign Pro. The kiosk shows six digits.',
      '<b>Six-digit code.</b> The digits the kiosk shows. They last 15 minutes.',
      '<b>Name.</b> Such as "Entrance kiosk".',
      '<b>Venue.</b> Which venue\'s map it shows.',
      '<b>Where it stands.</b> The kiosk position on the map: "You are here" and the routes start there.',
      '<b>Pair a screen.</b> The kiosk shows the map within seconds.'] }],
    tips: [['📴', 'A kiosk keeps the last published map. If the network or the server stops, it goes on showing the way.'], ['🧾', 'The licence counts kiosk screens. A kiosk over the licence still works, with a mark.']] },
  { id: 'kiosk', title: 'What visitors see on the kiosk', minutes: 5,
    lead: 'The kiosk invites visitors, finds what they look for in a touch or a word, and shows the way on a 3D map.',
    shots: [{ img: 'kiosk-idle', cap: 'The kiosk waiting for a visitor: the whole building turning slowly in 3D.', pins: [
      '<b>Touch to find your way.</b> In each language of the venue. A touch anywhere starts.',
      '<b>Floors.</b> The floors of the building.',
      '<b>Today\'s offers.</b> The lines of the live list, one after another.'] },
      { img: 'kiosk-home', cap: 'The start page, after a touch.', pins: [
      '<b>Search.</b> A place, a person\'s name or a word, such as "shoes" or "toilets". The kiosk\'s own keyboard opens.',
      '<b>Nearest to you.</b> Toilets, ATM, prayer room, lift, with the walking time.',
      '<b>Today\'s offers.</b> The live list. A touch shows the way to the place.',
      '<b>Tours.</b> The venue\'s tours.',
      '<b>Categories.</b> All, nearest to you, and each category, then every place from A to Z.',
      '<b>Languages.</b> EN, ع, 中 and the other languages of the venue.',
      '<b>Larger text, step-free.</b> Bigger letters; routes without stairs and escalators.',
      '<b>Floors.</b> See another floor.',
      '<b>2D or 3D, turn, zoom.</b> The map from above or in 3D; all floors; turn, zoom and centre.'] },
      { img: 'kiosk-route', cap: 'The way to Lumen Cinema, on Level 2.', pins: [
      '<b>The route.</b> Drawn on the map, with the lift to take. The floors on the way are marked.',
      '<b>Walk the route.</b> The map follows the way, floor by floor.',
      '<b>Read aloud.</b> The kiosk speaks the steps.',
      '<b>Step-free route.</b> The way without stairs and escalators.',
      '<b>The steps.</b> Written out, with the distance of each. Under them, a QR code takes the route to the visitor\'s phone.',
      '<b>Start over.</b> Back to the start. After a minute without a touch the kiosk goes back by itself.'] }],
    tips: [['🎙️', 'Search by voice and the 2D start can be switched on in <a href="#look">Look</a>.']] },
  { id: 'phone', title: 'The map on visitors\' phones', minutes: 3,
    lead: 'Visitors take the way with them: a QR code on the kiosk or on a sticker opens the same map on their phone, with no app.',
    shots: [{ img: 'phone', cap: 'The way to Lumen Cinema on a phone, taken from Kiosk 1.', pins: [
      '<b>The route.</b> The same route, from the kiosk or the sticker the phone scanned.',
      '<b>Walk the route.</b> Follows the way, floor by floor.',
      '<b>Step-free route.</b> The way without stairs and escalators.',
      '<b>Language and access.</b> Language, larger text and step-free.'] },
      { img: 'stickers', cap: 'QR stickers for the walls of Lumen Mall.', pins: [
      '<b>Print.</b> Prints one sticker for each kiosk position and QR sticker point.',
      '<b>A sticker.</b> "Scan for the way" in each language, with the spot it stands at.'] }],
    steps: [
      ['Switch the phone map on', 'In <b>Look</b>, tick <b>Let visitors take the map on their phone</b>.'],
      ['Make it reachable', 'Phones must reach this server: on the same Wi-Fi, or through a public address set in <a href="#settings">Settings</a>.'],
      ['Print the stickers', 'In <b>Kiosks</b>, press <b>Print QR stickers</b> and put them on the walls at the points on the map.']],
    tips: [['📵', 'When the phone map is off, the QR code on the kiosk holds the steps as text, which works on any phone.']] },
  { id: 'look', title: 'Look', minutes: 3,
    lead: 'The languages, colours, logo and behaviour of the venue\'s kiosks, and the phone map.',
    shots: [{ img: 'look', cap: 'The look of Lumen Mall\'s kiosks.', pins: [
      '<b>Languages on the kiosk.</b> English, Arabic, Chinese, Spanish, French. The first is the one the kiosk starts in.',
      '<b>Name of the venue.</b> In each language.',
      '<b>Colours.</b> Background, buttons, route and floor. <b>Hipersign colours</b> puts them back.',
      '<b>Logo on the kiosk.</b> Your logo, in place of the venue\'s name.',
      '<b>How the kiosk behaves.</b> Start with the 2D map; moving visitors on the 3D map; search by voice; and the seconds without a touch before the kiosk goes back to the start.',
      '<b>Map on visitors\' phones.</b> Switch it on, copy its address, or make a new address (the old address and printed stickers stop working).'] }] }
]},
{ group: 'Figures and settings', icon: '📊', topics: [
  { id: 'insights', title: 'Insights', minutes: 3,
    lead: 'What visitors looked for, when, and in which language. Only counts are kept: no names, pictures or phone numbers of visitors.',
    shots: [{ img: 'insights', cap: 'The last 30 days at Lumen Mall.', pins: [
      '<b>7, 30 or 90 days, CSV.</b> The period, and the figures as a spreadsheet file.',
      '<b>Totals.</b> Visitors helped, routes shown, maps opened on phones, step-free routes.',
      '<b>Visitors by day.</b>',
      '<b>Busiest hours.</b> When to staff the information desk.',
      '<b>Most wanted places.</b> Where visitors go.',
      '<b>Searched but not found.</b> Words visitors typed with no result. <b>Add to…</b> adds the word to a place, so the next visitor finds it.',
      '<b>What visitors type.</b> The most searched words.',
      '<b>Languages used.</b> Which languages visitors chose.'] }] },
  { id: 'versions', title: 'Versions and the venue file', minutes: 2,
    lead: 'Every publish is kept, with who published it and the note.',
    shots: [{ img: 'versions', cap: 'The versions of Lumen Mall.', pins: [
      '<b>Live now.</b> The version visitors see.',
      '<b>Put this version back.</b> Publishes an earlier version again as a new one, so going back can be undone too.',
      '<b>Download the venue file.</b> The whole venue in one file, to keep or to open on another server (New venue → From a venue file).',
      '<b>Delete this venue.</b> The map, its versions and its figures are deleted for good. You type the name to confirm.'] }] },
  { id: 'settings', title: 'Settings', minutes: 2,
    lead: 'Settings for the whole Way Pro server.',
    shots: [{ img: 'settings', cap: 'Way Pro settings.', pins: [
      '<b>Public address of this server.</b> Used in the QR codes for phones, such as <code>https://way.example.com</code>. Leave it empty to use the address the kiosk itself uses.',
      '<b>Save.</b>',
      '<b>Licence.</b> The trial days left, or how many kiosks this server is licensed for.'] }] },
  { id: 'users', title: 'Users and access', minutes: 3,
    lead: 'Give everyone who works in Way Pro their own account.',
    shots: [{ img: 'users', cap: 'Users and access.', pins: [
      '<b>Add user.</b> A new account with its first password.',
      '<b>The accounts.</b> Role, access, last sign-in and status. An account can be switched off without deleting it.',
      '<b>Sign-in.</b> Two-step sign-in for everyone, or sign-in with Active Directory.',
      '<b>Security.</b> HTTPS only for other computers, sign out when idle, password rules and locking after wrong passwords.'] }] },
  { id: 'licence', title: 'Licence and features', minutes: 2,
    lead: 'What this server\'s licence includes, read from the licence itself.',
    shots: [{ img: 'licence', cap: 'Licence and features.', pins: [
      '<b>Customer and Machine ID.</b> The Machine ID identifies this server; Hipersign makes the licence for it.',
      '<b>Way Pro.</b> How many kiosk screens, the 3D map, and each feature.',
      '<b>Print / PDF.</b> A page to send to your supplier.'] }],
    tips: [['⏳', 'When a licence ends, kiosks keep working with a mark and changes are locked until it is renewed. Evacuation still works.'], ['🧊', 'A 2D licence shows the map from above only; the 3D map is in the Plus tier.']] }
]},
{ group: 'Help', icon: '🛟', topics: [
  { id: 'troubleshooting', title: 'Troubleshooting', minutes: 4,
    lead: 'The usual problems, and what to check first.',
    faq: [
      ['The kiosk shows six digits', 'It is not paired, or it was removed. Pair it under Kiosk screens with the digits it shows.'],
      ['The kiosk says nothing is published', 'Publish the venue once. A kiosk shows only a published map.'],
      ['My change is not on the kiosk', 'Publish it. A kiosk takes the new map when the visitor in front of it has finished. Closures and the notice in Live control need no publishing.'],
      ['A place has no route', 'Test a route to it on the map. Check that its room has a door on a walkway, and that the lifts or stairs have the same sign on each floor.'],
      ['Evacuation shows no route', 'Mark at least one room on each floor as a way out of the building.'],
      ['Phones cannot open the map', 'Switch on the phone map in Look, and set a public address in Settings if visitors are not on your Wi-Fi.'],
      ['The kiosk is offline', 'It keeps showing the last map. Check its network; it reconnects by itself.'],
      ['The 3D map is slow', 'Switch off moving visitors in Look, or start with the 2D map. Use a kiosk PC with a graphics chip.']],
    more: `<h3>Privacy</h3><p>Way Pro keeps only counts: how many visitors, which places, which words, which languages, by day and hour. No names, pictures or phone numbers of visitors.</p>` },
  { id: 'glossary', title: 'Words used in Way Pro', minutes: 2,
    lead: 'The words this guide and the pages use, in one place.',
    glossary: [
      ['Venue', 'One building or site with its own map, directory and kiosks.'],
      ['Floor', 'One level of the venue, with its short sign (P, G, 1).'],
      ['Room', 'A shape on the map that belongs to a place.'],
      ['Place', 'What visitors search: a shop, department, gate, meeting room.'],
      ['Category', 'A group of places, with its colour and icon.'],
      ['Walkway', 'Where people walk: inside the floor outline and outside the rooms.'],
      ['Kiosk position', 'Where a kiosk stands on the map: "You are here".'],
      ['QR sticker point', 'Where a QR sticker hangs; a phone that scans it starts there.'],
      ['Live list', 'What is on today: offers, doctors, departures, meetings.'],
      ['Tour', 'A route through several stops, one after another.'],
      ['Publish', 'Sends the map to the kiosks and phones.'],
      ['Live control', 'Closures, a notice and evacuation, sent without publishing.'],
      ['Step-free', 'A route without stairs and escalators.'],
      ['Machine ID', 'The code that identifies the server for its licence.']] }
]}
];
