// Hipersign Meet Pro user guide: the content (English). The same format as the Sign Pro guide (../content.js): each topic has
// id, title, lead, minutes, shots [{img, pins: [text per numbered mark], cap}], steps, tips, faq, more.
// The pictures come from tools/guide/meet/capture_all.py; each shot's pins follow the order of its marks there.
window.GUIDE = [
{ group: 'Getting started', icon: '🚀', topics: [
  { id: 'welcome', title: 'Welcome to Meet Pro', minutes: 2, flow: true,
    lead: 'Meet Pro runs a meeting room: guests share their screen without a cable, the room screens change by themselves, a touch panel on the table runs the room, and the room calendar is on the door and on the screen.',
    body: `<p>The <b>room PC</b> (a Hipersign controller or another PC running the Pro Suite) is connected to the room\'s screens, camera, microphone and speakers. It shows what people share, the room camera, PCs and web pages, arranged on the screens. You set it up from the <b>console</b>, a web page, so nothing is installed on your own PC.</p>
      <p>People in the meeting never need the console. They walk in, read the <b>sharing code</b> on the welcome screen, and share from their laptop or phone. A <b>touch panel</b> on the table changes the layout, the sound and the lights, and ends the meeting.</p>`,
    shots: [{ img: 'welcome', cap: 'The welcome screen guests see when they walk in: the room\'s name, the next meeting, the guest Wi-Fi, and the address and code to share.', pins: [] }],
    tips: [['💡', 'New here? Start with <a href="#quickstart">Your meeting room in 10 minutes</a>. It walks you through everything once, in order.'],
      ['🧪', 'No screens connected yet? An administrator can open the <b>Simulator</b> from the account menu: it draws the room screens in a browser tab, with a demo camera and laptop, so you can practise everything in this guide.']] },
  { id: 'quickstart', title: 'Your meeting room in 10 minutes', minutes: 10, quick: true,
    lead: 'Five steps from a new room PC to a room people can share to. Tick each step as you finish it.',
    steps: [
      ['Sign in', 'Open the room PC\'s address in Chrome or Edge, sign in, and choose your own password the first time.', 'signin', '#signin'],
      ['Name the room', 'Open <b>Room &amp; sharing</b>, type the room\'s name, a welcome message and the guest Wi-Fi name, choose the room camera and the laptop cable input, and press <b>Save</b>.', 'room-settings', '#room-settings'],
      ['Check the screens', 'Open <b>Displays &amp; screen power</b> and check the screens and their size. Add the screens\' power control so the room switches them on and off.', 'displays', '#displays'],
      ['Share once yourself', 'On a laptop on the same network open the address on the welcome screen, type the code and press <b>Share my screen</b>. Your screen appears in the room.', 'share', '#share'],
      ['Pair the touch panel', 'On the tablet on the table open <code>/panel</code>; it shows six digits. In the console open <b>Touch panels &amp; controls</b> → <b>Pair a panel</b> and type them.', 'panels', '#panels']],
    tips: [['🎉', 'That is a working room. The calendar, the idle screen, the meeting AI and bring-your-own-meeting all build on it.']] },
  { id: 'console', title: 'The console at a glance', minutes: 3,
    lead: 'The console is the web page where you set up and look after the room. Every page has the same top bar and menu, so you only learn it once.',
    shots: [{ img: 'console', cap: 'The console with the Meeting room page open.', pins: [
      '<b>Product switcher.</b> Shows the Hipersign product you are in (Meet Pro). If the PC also runs Wall Pro, Book Pro, Sign Pro, Queue Pro or Way Pro, you switch to them here. The version number is beside it.',
      '<b>Status.</b> The engine that draws the room screens, how many inputs have a signal, and whether a laptop cable is plugged in. Green is good, amber needs a look.',
      '<b>? Help.</b> Ask a question in your own words, or open this guide.',
      '<b>Search.</b> Find any page, button, source or layout by typing. Shortcut: <kbd>Ctrl</kbd> + <kbd>K</kbd>.',
      '<b>Language.</b> English, العربية (Arabic) or 简体中文 (Chinese). Each person chooses their own.',
      '<b>Your account.</b> Your name and role. Opens Customise menu, the Simulator (administrators), Classic look, Change password and Sign out.',
      '<b>Main menu.</b> The Meet Pro pages on top, Settings below. You only see the pages your role allows.'] }],
    tips: [['💡', 'Prefer the older layout? Open your account menu and choose <b>Classic look</b>. Every feature is the same in both looks.'],
      ['🧭', '<b>Customise menu</b> (bottom of the menu) hides pages you never use. Hidden pages are still there for others.']] },
  { id: 'signin', title: 'Sign in, password and roles', minutes: 3,
    lead: 'Everyone who looks after the room signs in with their own user name, so the event log shows who did what. What you can change depends on your role. Guests who share need no account.',
    shots: [{ img: 'signin', cap: 'The sign-in page.', pins: ['<b>User.</b> Your user name, given by your administrator.', '<b>Password.</b> Your password. The first time, choose your own.', '<b>Sign in.</b> Opens the console.', '<b>Forgot password?</b> Sends a link to choose a new password to your account\'s email address. No email on the account? An administrator sets a new password for you.'] }],
    steps: [
      ['Open the address', 'On the room PC itself open <code>http://localhost:8080</code>. From another PC open <code>http://&lt;room PC name or address&gt;:8080</code>. Chrome and Edge work best.'],
      ['Sign in', 'Type your user name and password and press <b>Sign in</b>. A new room PC starts with the user <b>admin</b> and the password <b>admin</b>.'],
      ['Choose your own password', 'The first time, Meet Pro asks for a new password (8 characters or more, unless your administrator asked for longer).'],
      ['Two-step sign-in (if switched on)', 'If your administrator switched it on, the page also asks for the 6-digit code from your authenticator app.']],
    more: `<h3>What each role can do</h3><table class="t"><tr><th>Role</th><th>Can do</th></tr>
      <tr><td><b>Operator</b></td><td>Run meetings: let presenters in, change the screen layout, switch the camera and captions, end meetings, book and extend the room.</td></tr>
      <tr><td><b>Editor</b></td><td>Everything an operator can, and the room settings, sources, layouts, displays, touch panels, room controls and the idle screen.</td></tr>
      <tr><td><b>Administrator</b></td><td>Everything, including the calendar connection, the meeting AI, users and access, the licence and system settings.</td></tr></table>`,
    tips: [['🔒', 'Change your password any time from your account menu (top right) → <b>Change password</b>.']] }
]},
{ group: 'The meeting room', icon: '🏢', topics: [
  { id: 'room', title: 'The Meeting room page', minutes: 4,
    lead: 'The Overview shows what is happening in the room now: who is sharing, the meeting, the camera, the screens and today\'s bookings. You can run the whole meeting from here.',
    shots: [{ img: 'room', cap: 'The Boardroom during a meeting: a guest shares her laptop and the laptop cable is plugged in.', pins: [
      '<b>Draw, Open room control, Show the meeting room on the wall.</b> Draw opens the whiteboard, room control opens the page for a tablet, and the last button puts the room\'s welcome screen back on the screens.',
      '<b>Now.</b> How many people share, whether a meeting is running, who waits to share, and the room\'s booking.',
      '<b>Sharing code.</b> The 4-digit code guests type to share. <b>New code</b> makes another one at once; End meeting also makes a new one.',
      '<b>Who is sharing.</b> Each presenter, the screen they are on and where they share from. <b>Stop</b> takes one off the screens.',
      '<b>Screen layout.</b> How the shares fill the screens: Automatic, Full screen, Side by side, Four screens, or Presenter with camera.',
      '<b>The meeting.</b> Start meeting and End meeting, the room camera on or off, and captions (with the meeting AI).',
      '<b>Room screens.</b> A live picture of the screens. Drag a source onto a window, or drop a picture or video from your computer.',
      '<b>Today in this room.</b> The meeting now and the next ones, from the room\'s calendar.'] }],
    steps: [
      ['Let a presenter in', 'If the host lets each presenter in, a waiting guest shows in amber with <b>Let in</b> and <b>Decline</b>.'],
      ['Change the layout', 'Press a layout button. <b>Automatic</b> shows one share full screen and two or more side by side.'],
      ['End the meeting', 'Press <b>End meeting</b>. Every share stops, the camera switches off, the sharing code changes and the welcome screen comes back.']],
    tips: [['🧹', 'End meeting is the room\'s “reset” button. With the calendar connected, the room can also reset itself when the last meeting ends (see <a href="#calendar">Calendar</a>).']] },
  { id: 'room-settings', title: 'Room and sharing settings', minutes: 4,
    lead: 'The room\'s name, its welcome screen, the camera, the laptop cable, and the ways guests share: the browser, AirPlay, Miracast and the cable.',
    shots: [{ img: 'room-settings', cap: 'Room & sharing for the Boardroom.', pins: [
      '<b>Room name.</b> Shown on the welcome screen, the touch panel, the share page and to iPhones looking for a screen.',
      '<b>Welcome message and guest Wi-Fi.</b> A line under the room\'s name, and the Wi-Fi guests join to share.',
      '<b>Room camera.</b> The camera used by “Presenter with camera” and lent to laptops (see <a href="#byom">Bring your own meeting</a>).',
      '<b>Laptop cable.</b> The HDMI input of the table cable. Its picture comes on as soon as a laptop is plugged in.',
      '<b>Automatic and host approval.</b> Change the screens by themselves when people start or stop sharing; and, if you want, let the host approve each presenter first.',
      '<b>Screens on and off.</b> Switch the screens on when someone presents and off at End meeting (needs Screen power on the Displays page).',
      '<b>AirPlay.</b> iPhones, iPads and Macs mirror with Screen Mirroring, no app. Optionally ask for the code the first time each device mirrors in a meeting.',
      '<b>Miracast.</b> Android phones and Windows laptops project with no app. Needs a Wi-Fi card in the room PC and Windows\' Wireless Display feature.',
      '<b>Drawing on the touch screen.</b> The room\'s touch screen draws on the picture: annotation and whiteboard.',
      '<b>Idle switch-off.</b> Switch the screens off after so many minutes with nothing on them (0 = never).'] }],
    more: `<h3>The ways to share</h3><table class="t"><tr><th>Way</th><th>For</th><th>How</th></tr>
      <tr><td><b>Browser</b></td><td>Any laptop (Windows, Mac, Linux, Chromebook)</td><td>Open the address on the welcome screen, type the code, press Share my screen</td></tr>
      <tr><td><b>Hipersign Share app</b></td><td>Android phones and tablets</td><td>Scan the QR code on the welcome screen</td></tr>
      <tr><td><b>AirPlay</b></td><td>iPhone, iPad, Mac</td><td>Screen Mirroring → the room\'s name</td></tr>
      <tr><td><b>Miracast</b></td><td>Android, Windows</td><td>Cast / Smart View, or Windows + K</td></tr>
      <tr><td><b>Cable</b></td><td>Anything with HDMI</td><td>Plug it in</td></tr></table>
      <p>The share page uses HTTPS. The first time, the browser warns that the room PC\'s certificate is its own: choose <b>Advanced</b>, then <b>Continue</b>. Installing the room PC\'s certificate (steps at <code>/trust</code>) removes the warning for good.</p>`,
    tips: [['📶', 'Guests must be on a network that reaches the room PC: usually the guest Wi-Fi, if your IT team lets it reach the room PC.']] },
  { id: 'share', title: 'Share to the room screen', minutes: 3,
    lead: 'What guests do, with nothing to install: open the address, type the code, share. Hand this page to visitors and new staff.',
    shots: [{ img: 'share', cap: 'The share page on a guest\'s laptop.', pins: [
      '<b>Room code.</b> The code shown on the room screen and on the touch panel. It changes at the end of each meeting.',
      '<b>Your name.</b> Shown to the host and on the room screen, so everyone knows who is sharing.',
      '<b>Share my screen.</b> The browser asks what to share: the whole screen, a window, or a browser tab (a tab can share its sound too).',
      '<b>Camera, Photos or videos, PDF document.</b> From a phone: the phone\'s camera, pictures and videos from the phone, or a PDF shown page by page.'] }],
    steps: [
      ['Open the address', 'Type the address shown on the welcome screen (for example <code>https://10.20.6.10:8443/share</code>), or scan the QR code with a phone.'],
      ['Type the code and your name', 'The 4-digit code is on the room screen and on the touch panel.'],
      ['Share', 'Press <b>Share my screen</b> and choose what to share. While you share you can draw on the room screen, and <b>Stop sharing</b> takes you off.']],
    tips: [['🔊', 'To share the sound of a video, share a browser <b>tab</b> and tick “Also share tab audio”.'],
      ['📱', 'On iPhones and iPads use <b>Screen Mirroring</b>; on Android phones the free <b>Hipersign Share</b> app shares the whole screen.']] },
  { id: 'room-control', title: 'The room control page and the touch panel', minutes: 4,
    lead: 'People in the meeting run the room from a tablet on the table: the touch panel. The room control page is the same for a host on a laptop.',
    shots: [{ img: 'panel', cap: 'The touch panel on the Boardroom table.', pins: [
      '<b>Menu.</b> Home, Layout, Draw, Camera, Room (lights, blinds, climate) and Sound.',
      '<b>Share to this room.</b> The sharing code, the address and a QR code for phones, and the laptop cable.',
      '<b>Room booking.</b> The meeting now or next: check in, extend by 15 or 30 minutes, or book the room now when it is free.',
      '<b>Meeting buttons.</b> Start meeting, the camera, captions, screens on and off, mute, and End meeting.',
      '<b>Quick controls.</b> The room control buttons set up in the console, such as lights and blinds.',
      '<b>Settings.</b> The panel\'s own settings, behind the PIN set in the console.'] },
      { img: 'room-control', cap: 'The room control page (/room), for a host with a laptop.', pins: [
      '<b>Code and New code.</b> The sharing code; New code makes another one.',
      '<b>Screen layout.</b> How the shares fill the screens.',
      '<b>Presenters.</b> Who is on the screens, the laptop cable included. <b>Stop</b> takes one off.',
      '<b>Sound.</b> The room volume and Mute.',
      '<b>End meeting.</b> Stops every share, shows the welcome screen and changes the code.'] }],
    tips: [['🔐', 'Set a <b>settings PIN</b> for the panels (Touch panels &amp; controls), so nobody in a meeting can change a panel\'s setup.']] },
  { id: 'draw', title: 'Draw and whiteboard', minutes: 3,
    lead: 'Draw on whatever is on the room screens, or open a clean whiteboard, from a laptop, a phone, the touch panel or the room\'s touch screen. Save the drawing as a picture or a PDF.',
    shots: [{ img: 'draw', cap: 'Draw on the room screens, opened by the host from the Overview.', pins: [
      '<b>Pages.</b> Go back and forth between pages; + adds a page.',
      '<b>Whiteboard.</b> A clean white page instead of the picture.',
      '<b>Only host.</b> Only the host may draw; guests watch.',
      '<b>Save.</b> This page as a picture, or all pages as a PDF; a QR code takes it to a phone.',
      '<b>Tools.</b> Pen, highlighter, line, arrow, rectangle, circle, text and eraser.',
      '<b>Colours and widths.</b> The pen colour and how thick it draws.',
      '<b>Undo and clear.</b> Take back the last line, or clear the page.'] }],
    steps: [
      ['Start drawing', 'From the Overview press <b>Draw / whiteboard</b>. Guests press <b>Draw on the room screen</b> on the share page, or open <code>/draw</code> and type the code.'],
      ['Keep it', 'Press <b>Save</b> before the meeting ends: End meeting clears the drawing.']],
    tips: [['✍️', 'With “The room\'s touch screen draws on the picture” on (Room &amp; sharing), people draw straight on the screen with a finger.']] },
  { id: 'byom', title: 'Bring your own meeting', minutes: 3,
    lead: 'A laptop in a Teams, Zoom, Meet or Webex call uses the room\'s camera, microphone and speakers, and its call goes on the room screens. Nothing to install in the room.',
    shots: [{ img: 'byom', cap: 'Bring your own meeting.', pins: [
      '<b>Lend the room to a laptop.</b> Switches it on. The laptop opens the Room Connect page (or the Hipersign Room Connect app) and types the room code.',
      '<b>Camera, microphone, speakers.</b> Which of the room\'s devices the laptop gets.',
      '<b>Save.</b> Keeps the choice.'] },
      { img: 'connect', cap: 'Room Connect on the laptop: name, room code, Connect.', pins: ['<b>Your name.</b> Shown in the room.', '<b>Room code.</b> The same code as for sharing.', '<b>Connect.</b> The laptop gets the room camera and microphone; in the call, choose “Hipersign Room Camera”.'] }],
    steps: [
      ['On the laptop', 'Open <code>https://&lt;room PC&gt;:8443/connect</code> (or the Room Connect app), type your name and the room code, and press <b>Connect</b>.'],
      ['In the call', 'Choose <b>Hipersign Room Camera</b> as the camera and the room microphone; share your screen to the room as usual.']],
    tips: [['📷', 'A camera that is also a source on the room screens may be busy. Use the room camera in one place at a time.']] },
  { id: 'calendar', title: 'Calendar and room booking', minutes: 4,
    lead: 'Connect the room\'s calendar, and the welcome screen, the touch panel and the console show the meetings. People book from the panel, check in, and the room gets itself ready and resets itself.',
    shots: [{ img: 'calendar', cap: 'The Boardroom with the Wall Pro calendar during a booked meeting.', pins: [
      '<b>Now and next.</b> The calendar in use, the meeting now, the next one and the number today.',
      '<b>Calendar.</b> Microsoft 365, Google Workspace, a published calendar link (read-only), or Wall Pro\'s own calendar.',
      '<b>Titles and booking.</b> Show meeting titles (private meetings show only the organiser), and let people book from the panels.',
      '<b>Ready before, reset after.</b> Screens on and the welcome screen 2 minutes before each meeting; stop sharing, new code and screens off when the last one ends.',
      '<b>Give back unused rooms.</b> If nobody checks in (on a panel, or by sharing) within this time, the booking is freed.',
      '<b>Today.</b> The meetings of the day.',
      '<b>Extend or end.</b> Extend the meeting now by 15 minutes, or end it early.'] }],
    more: `<h3>Connecting a calendar</h3><table class="t"><tr><th>Calendar</th><th>What you need</th></tr>
      <tr><td><b>Microsoft 365 / Exchange Online</b></td><td>An app registration with the Calendars.ReadWrite permission, its client secret, and the room mailbox.</td></tr>
      <tr><td><b>Google Workspace</b></td><td>A service account key and the room calendar\'s ID.</td></tr>
      <tr><td><b>Published link (ICS)</b></td><td>The calendar\'s ICS address. Shows meetings only; booking and check-in need one of the others.</td></tr>
      <tr><td><b>Wall Pro calendar</b></td><td>Nothing: bookings are kept by the room PC and made from the panels and here.</td></tr></table>`,
    tips: [['🔍', 'Press <b>Check the calendar</b> after changing the connection: it shows today\'s meetings or the error from the calendar service.']] },
  { id: 'panels', title: 'Touch panels and room controls', minutes: 4,
    lead: 'Pair the tablets in the room, protect their settings with a PIN, and make buttons for the lights, blinds, projector screen and air conditioning.',
    shots: [{ img: 'panels', cap: 'Touch panels & controls in the Boardroom.', pins: [
      '<b>Panels, online, controls, PIN.</b> How many panels are paired and online, how many buttons there are, and whether the settings PIN is set.',
      '<b>Touch panels.</b> Each paired panel, its address and when it was last seen. Edit renames it or makes it a door panel; Remove unpairs it.',
      '<b>Pair a panel.</b> Type the six digits the tablet shows at <code>/panel</code>.',
      '<b>Settings PIN.</b> 4 to 8 digits that protect the panels\' settings.',
      '<b>Room controls.</b> The buttons on the panel: group, label and what each sends. Drag to change the order; <b>Press</b> tries one.',
      '<b>Add button.</b> A new button.'] },
      { img: 'panel-button', cap: 'A room control button.', pins: [
      '<b>Group and label.</b> Lights, Blinds, Display, Climate or Other, and the text on the button.',
      '<b>What it sends.</b> A network command (TCP or UDP), a serial command (RS232), a web address (HTTP), Wake-on-LAN, or a Wall Pro command.',
      '<b>Address.</b> Where it goes, and the text to send. A button can send several steps, with a wait between them.',
      '<b>Test.</b> Sends it now.',
      '<b>Save.</b> Keeps the button.'] }],
    tips: [['🧩', 'Most lighting, blind and air-conditioning controllers accept a web address or a network command; their manual lists them.']] },
  { id: 'idle', title: 'The idle screen', minutes: 3,
    lead: 'While nobody uses the room, the screens can play your own pictures, videos, web pages and messages, and stop the moment someone shares or a meeting starts.',
    shots: [{ img: 'idle', cap: 'The Boardroom\'s idle screen.', pins: [
      '<b>Playing now.</b> Whether the idle screen is playing, and why not (the room is in use, outside its hours).',
      '<b>Play the idle screen.</b> Switches it on, after so many idle minutes.',
      '<b>When.</b> From and until, and the days.',
      '<b>Share card in the corner.</b> Keeps a small card with the sharing code and QR code in the corner.',
      '<b>Slides.</b> The slides in order, each with its time. Drag to change the order.',
      '<b>Add a slide.</b> A picture or video, a web page, a text, or the sharing screen.',
      '<b>Preview and Save.</b> Preview opens the room screen\'s page as it will look; Save keeps the slides.'] },
      { img: 'idle-screen', cap: 'The idle screen playing a text slide, with the share card in the corner.', pins: [] }],
    tips: [['🎞', 'Videos must be MP4 (H.264) or WebM; pictures PNG, JPG or GIF. Upload them on the <b>Sources</b> page first.']] }
]},
{ group: 'Screens', icon: '🖥', topics: [
  { id: 'screen-control', title: 'Screen control', minutes: 4,
    lead: 'Screen control is where you arrange what the room screens show outside the sharing: the room camera, PCs, web pages and files. While <b>Live</b> is on, every change goes to the screens at once.',
    shots: [{ img: 'screen-control', cap: 'Screen control with the layout “Board meeting” on the two screens.', pins: [
      '<b>Sources.</b> Everything that can go on the screens. Drag one onto the screens, or press <b>+</b>.',
      '<b>Layout tabs.</b> One tab per saved layout. Click a tab to put that layout on the screens.',
      '<b>Tools.</b> Undo and Redo, snapping, Message…, Quick layouts, Grid…, Clear wall and Save as….',
      '<b>Live.</b> On: every change goes to the screens at once. Off: prepare first, then press <b>Take to wall</b>.',
      '<b>The room screens.</b> A live picture; each rectangle is a window. Drag a window to move it, drag its corner to resize.',
      '<b>Layout settings.</b> The layout\'s name, background and windows; click a window for its own settings.'] }],
    tips: [['🧭', 'Screen control is the same page as Wall Pro\'s Wall control. Its <a href="/guide/?p=wall#windows" target="_blank">window chapters</a> explain every setting.']] },
  { id: 'sources', title: 'Sources', minutes: 3,
    lead: 'A source is anything the room screens can show: the room camera, the laptop cable, a PC, a web page, a video, a picture or a PDF. Add each one once.',
    shots: [{ img: 'sources', cap: 'Sources in the Boardroom.', pins: [
      '<b>Add a source.</b> Upload a video, picture or PDF, find cameras on the network, or add a stream, a PC (VNC or RDP), a web page or an input by hand.',
      '<b>Filters.</b> All, on the screens now, needing attention (no signal), or not used.',
      '<b>Search and folders.</b> Find by name, address or folder.',
      '<b>A source.</b> Its picture, kind, address, format and status; Use, Edit and Delete.'] }],
    tips: [['📎', 'Shares from guests are not sources: they appear by themselves while someone shares.']] },
  { id: 'layouts', title: 'Layouts and schedules', minutes: 3,
    lead: 'A layout is a saved arrangement of the screens, recalled in one click from the console, the touch panel or a schedule.',
    shots: [{ img: 'layouts', cap: 'The Boardroom\'s layouts.', pins: [
      '<b>New layout.</b> Start a layout from empty screens or from a copy of what is on them.',
      '<b>Folders and filters.</b> One folder, favourites, scheduled or locked layouts.',
      '<b>A layout.</b> A small drawing of its windows and its description. <b>On the wall</b> marks the layout on the screens now.',
      '<b>Recall to wall.</b> Puts the layout on the screens.'] }],
    steps: [
      ['Change the screens by the clock', 'Further down the page, under Schedules, choose a layout or <b>Turn screens off</b>, the days and the time, then <b>Add schedule</b>.'],
      ['The ready layouts', 'Every room PC has <b>Meeting room</b> (the welcome screen and the shares), <b>Test pattern</b> and <b>Display numbers</b>.']],
    tips: [['🔒', 'Lock the layouts people rely on (⋯ → Lock). Only administrators can change a locked layout.']] },
  { id: 'displays', title: 'Displays and screen power', minutes: 4,
    lead: 'How many screens the room has and how they are arranged, and the control that switches them on and off.',
    shots: [{ img: 'displays', cap: 'Displays & screen power for the Boardroom\'s two screens.', pins: [
      '<b>Screens and their size.</b> The name, the screens across and down, and each screen\'s resolution.',
      '<b>Outputs.</b> Which output of the room PC feeds which screen.',
      '<b>Apply.</b> Saves the arrangement.',
      '<b>Screen power.</b> The screens\' power control: Samsung MDC, LG, PJLink (projectors and many displays) or Wake-on-LAN, over the network or RS232.'] }],
    steps: [['Check the cables', 'Recall the layout <b>Display numbers</b>: each screen shows its number, so you see at once if two cables are swapped.']],
    tips: [['💤', 'With screen power set up, the room switches the screens on when someone presents and off at End meeting or after the idle minutes (Room &amp; sharing).']] },
  { id: 'audio', title: 'Sound', minutes: 2,
    lead: 'The room\'s volume, which output the sound goes to, and which windows may play sound.',
    shots: [{ img: 'audio', cap: 'Audio.', pins: [
      '<b>Room output.</b> The volume, Mute, and the sound output (the screens\' speakers, a sound bar or an amplifier).',
      '<b>Sound from windows.</b> Which source\'s sound plays. Shares play their own sound when the presenter shares it.'] }],
    tips: [['🔈', 'People change the volume from the touch panel; this page sets where the sound goes.']] }
]},
{ group: 'AI and recordings', icon: '✨', topics: [
  { id: 'ai', title: 'Meeting Room Private AI', minutes: 5,
    lead: 'Live captions on the screens, meeting notes with decisions and action items, voice commands, people counting and camera framing, all worked out on the room PC. Sound and text never leave it.',
    shots: [{ img: 'ai', cap: 'The meeting AI settings.', pins: [
      '<b>Switch it on.</b> Starts the meeting AI on this PC. It can be tried during the trial; afterwards it needs the yearly AI add-on.',
      '<b>Models.</b> The speech model for captions and the text model for notes; larger models are better and need more memory.',
      '<b>Keep for.</b> How many days transcripts and notes are kept; the graphics card is used when there is one.',
      '<b>Live captions.</b> Captions during meetings, the language spoken, the microphone, and where and how big they show.',
      '<b>Smart room.</b> Count people with the room camera, screens on when someone walks in, free unused bookings, voice commands, auto framing and following the presenter.'] }],
    more: `<h3>Voice commands</h3><p>Say the wake word (for example “Wall Pro”), then: start the meeting, end the meeting, captions on, captions off, camera on, camera off, screens on, screens off, one screen big, side by side, show all four, automatic layout.</p>
      <h3>Languages</h3><p>Captions and notes work in English, Hindi, Arabic, Chinese (Mandarin and Cantonese), Spanish, German, Italian and French, or the language can be detected.</p>`,
    tips: [['🖥', 'The AI needs a strong room PC: 16 GB of memory at least, 32 GB or a graphics card advised. The page says if this PC is too small.']] },
  { id: 'recordings', title: 'Recordings', minutes: 2,
    lead: 'Record what the room screens show, for example a training session, to a video file on the room PC.',
    shots: [{ img: 'recordings', cap: 'Recordings.', pins: [
      '<b>Record….</b> What to record, the name, when to stop, and the quality.',
      '<b>Recording now, saved, space.</b> Running recordings, recordings kept, and the free disk space.',
      '<b>The recordings.</b> Play, download or delete each one.',
      '<b>Where and how.</b> The folder, quality and frame rate, and when old recordings are deleted.'] }],
    tips: [['⚖️', 'Tell people when a meeting is recorded. Your company\'s rules on recording apply.']] }
]},
{ group: 'Settings', icon: '⚙️', topics: [
  { id: 'users', title: 'Users and access', minutes: 3,
    lead: 'Give everyone who looks after rooms their own account. Guests who only share need no account.',
    shots: [{ img: 'users', cap: 'Users and access.', pins: [
      '<b>Add user.</b> A new account with its first password.',
      '<b>The accounts.</b> Role, access, last sign-in and status. <b>Edit</b> changes a person; an account can be switched off without deleting it.',
      '<b>Sign-in.</b> Two-step sign-in for everyone, or sign-in with Active Directory.',
      '<b>Security.</b> HTTPS only for other computers, sign out when idle, password rules and locking after wrong passwords.'] }],
    tips: [['🏢', '<b>Single sign-on</b> lets people sign in with Microsoft 365, Google Workspace or another company account.']] },
  { id: 'licence', title: 'Licence and features', minutes: 2,
    lead: 'What this room PC\'s licence includes, read from the licence itself.',
    shots: [{ img: 'licence', cap: 'Licence and features.', pins: [
      '<b>Customer and Machine ID.</b> The Machine ID identifies this PC; Hipersign makes the licence for it.',
      '<b>Meet Pro.</b> The edition (Standard or Plus), and each feature it includes, wireless sharing among them.',
      '<b>Print / PDF.</b> A page to send to your supplier.'] }],
    steps: [['Activate a licence', 'On <b>System</b> → <b>Licence</b> press <b>Activate online</b>. With no internet, press <b>No internet?</b> and send the Machine ID to Hipersign, then <b>Add licence key</b>.']],
    tips: [['⏳', 'A new room PC runs a 30-day trial with every feature. When wireless sharing\'s trial ends, guests can no longer share until there is a licence; the screens, the cable and the panels keep working.']] },
  { id: 'eventlog', title: 'Event log', minutes: 2,
    lead: 'Every change by people, the touch panels, schedules and the room PC itself is written to the event log, with who did it and when.',
    shots: [{ img: 'eventlog', cap: 'The event log.', pins: ['<b>Download CSV.</b> The log as a spreadsheet file.', '<b>Categories.</b> Show only Room, layouts, sources, users and so on.', '<b>The events.</b> Time, who, category, what happened and the result.'] }],
    tips: [['🔎', 'Who ended a meeting, who shared, which panel booked the room: choose <b>Room</b>.']] },
  { id: 'system', title: 'System, updates and backup', minutes: 3,
    lead: 'The System page shows the room PC\'s health and holds its settings: updates, licence, clock, control systems, backup and alerts.',
    shots: [{ img: 'system', cap: 'The top of the System page.', pins: [
      '<b>Room screens engine.</b> The program that draws the room screens: its state, graphics and frame rate. <b>Restart</b> it if the screens stop.',
      '<b>Health.</b> Processor, memory, graphics, disk and how long it has run.',
      '<b>Updates.</b> The installed version; upload an update package.',
      '<b>Language and licence.</b> The room PC\'s language, and the licence state with the Machine ID.'] }],
    tips: [['💾', 'Download a backup (further down the page) after the room is set up, and keep it off the room PC.']] },
  { id: 'api', title: 'API and control systems', minutes: 2,
    lead: 'Crestron, AMX, Extron, Q-SYS or your own software can run the room: the same commands work in the console, over Telnet, RS232 and HTTP.',
    shots: [{ img: 'api', cap: 'API and control.', pins: ['<b>The command console.</b> Type a command (try <code>HELP</code>) and press Run.', '<b>Ready-made commands.</b> Each can be run here or copied as an HTTP call.', '<b>Developer kit.</b> The API reference and clients.'] }],
    more: `<h3>Room commands</h3><table class="t"><tr><th>Command</th><th>What it does</th></tr>
      <tr><td><code>ROOM END</code></td><td>Ends the meeting (and makes a new code)</td></tr><tr><td><code>ROOM CODE</code>, <code>ROOM STATUS</code></td><td>The sharing code; who is sharing and waiting</td></tr>
      <tr><td><code>ROOM LAYOUT side</code></td><td>The screen layout: auto, full, side, quad or camera</td></tr><tr><td><code>ROOM APPROVE ALL</code>, <code>ROOM STOP 1</code></td><td>Let waiting presenters in; stop the share on screen 1</td></tr>
      <tr><td><code>LAYOUT RECALL "Board meeting"</code></td><td>Puts a layout on the screens</td></tr><tr><td><code>AUDIO VOLUME 60</code>, <code>AUDIO MUTE</code></td><td>Volume and mute</td></tr>
      <tr><td><code>STATUS?</code></td><td>The room PC\'s state</td></tr></table><p>Type <code>HELP</code> in the command console for the full list on your version.</p>`,
    tips: [['🔑', 'The API key is on <b>System</b> → <b>Control systems</b>.']] }
]},
{ group: 'Help', icon: '🛟', topics: [
  { id: 'troubleshooting', title: 'Troubleshooting', minutes: 4,
    lead: 'The usual problems, and what to check first.',
    faq: [
      ['Guests cannot open the share page', 'They must be on a network that reaches the room PC (often the guest Wi-Fi is kept apart: ask IT). The address starts with <b>https://</b> and port 8443. The first time, the browser warns about the certificate: Advanced, then Continue.'],
      ['The code is refused', 'The code changes at every End meeting and with New code. Read it again from the room screen or the touch panel.'],
      ['The share is black or jerky', 'Sharing a whole screen with a video uses a lot; share the window or the browser tab instead. A slow Wi-Fi makes the picture jerky: try the cable.'],
      ['No sound from a shared video', 'Share a browser <b>tab</b> and tick “Also share tab audio”. Check the room is not muted (touch panel or Audio).'],
      ['iPhones do not see the room', 'AirPlay must be on (Room &amp; sharing) and the iPhone on the same network as the room PC.'],
      ['The touch panel says it is reconnecting', 'The tablet lost the network or the room PC restarted. It reconnects by itself; if not, reload the page.'],
      ['The meeting from the calendar is missing', 'On <b>Calendar</b> press <b>Check the calendar</b>: it shows the error from Microsoft 365 or Google.'],
      ['The screens stay off', 'Check Screen power on <b>Displays</b> and that the screens\' network control is switched on in their own menu.'],
      ['Support asks for a diagnose file', 'On <b>System</b> → <b>Diagnose and maintenance</b> press <b>Download the diagnose file</b>. It holds no passwords.']] },
  { id: 'glossary', title: 'Words used in Meet Pro', minutes: 2,
    lead: 'The words this guide and the console use, in one place.',
    glossary: [
      ['Room PC', 'The PC connected to the room\'s screens, camera and speakers, that runs Meet Pro.'],
      ['Console', 'The web page where you set up and look after the room, from any PC.'],
      ['Sharing code', 'The 4-digit code guests type to share; it changes after each meeting.'],
      ['Presenter', 'Someone sharing their screen to the room.'],
      ['Welcome screen', 'What the room screens show when nobody shares: the room\'s name, the next meeting and how to share.'],
      ['Idle screen', 'Your own slides played while the room is not in use.'],
      ['Touch panel', 'A tablet in the room that runs the meeting.'],
      ['Door panel', 'A tablet outside the room that shows its bookings (Book Pro).'],
      ['Room control button', 'A button on the touch panel that sends a command to lights, blinds or other equipment.'],
      ['Room Connect', 'Lends the room\'s camera, microphone and speakers to a laptop in a call.'],
      ['AirPlay / Miracast', 'Built-in screen mirroring on Apple devices / Android and Windows.'],
      ['Check-in', 'Confirming a booked meeting has started, on a panel or by sharing.'],
      ['Layout', 'A saved arrangement of the room screens.'],
      ['Source', 'Anything the room screens can show: the camera, the cable, a PC, a web page, a file.'],
      ['Machine ID', 'The code that identifies the room PC for its licence.']] }
]}
];
