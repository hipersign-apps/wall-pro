// 18 Dec 2026 (Sign Pro R4, competitor plan row 5): 150 more ready-made slides (302 in total). Five new shapes (a menu
// with six prices, picture above the words, a timeline, two plans side by side, a framed photo) and the shapes of the
// earlier sets, for more kinds of place: HR and internal news, sports clubs, factories and warehouses, kids and daycare,
// IT and telecom, and more for the others. In English; the Private AI translate button makes other languages.
(function () {
  if (!window.HSDesign || !HSDesign.templates || !HSDesign.SHAPES) return;
  const prev = HSDesign.templates;
  Object.assign(HSDesign.CATS, { hr: 'HR & internal', sports: 'Sports & clubs', factory: 'Factory & warehouse', kids: 'Kids & daycare', tech: 'IT & telecom' });
  let n = 0; const id = () => 'z' + (++n).toString(36) + Math.random().toString(36).slice(2, 6);
  const T = o => Object.assign({ id: id(), x: 0, y: 0, w: 50, h: 10, radius: 0, opacity: 100, font: 'brand' }, o);
  const tx = (text, x, y, w, h, size, weight, color, more) => T(Object.assign({ type: 'text', text, x, y, w, h, size, weight, color }, more || {}));
  const P = Object.assign({}, HSDesign.SHAPES, {
    // A menu or price list with six lines in two columns.
    menu6: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      tx(t[0], 5, 5, 72, 13, 8, 800, L), T({ type: 'logo', x: 84, y: 4, w: 11, h: 14 }),
      T({ type: 'shape', x: 5, y: 20, w: 12, h: 0.8, fill: A }),
      T({ type: 'prices', x: 5, y: 25, w: 42, h: 60, size: 4.6, color: L, accent: A, rows: [0, 1, 2].map(i => ({ name: t[1 + i * 2], price: t[2 + i * 2], note: '' })) }),
      T({ type: 'prices', x: 53, y: 25, w: 42, h: 60, size: 4.6, color: L, accent: A, rows: [3, 4, 5].map(i => ({ name: t[1 + i * 2], price: t[2 + i * 2], note: '' })) }),
      tx(t[13], 5, 89, 90, 7, 3.4, 500, L, { opacity: 80 })] }),
    // A picture across the top, the words below.
    vsplit: (t, [P0, S, A, K, L]) => ({ bg: L, els: [
      T({ type: 'shape', x: 0, y: 0, w: 100, h: 52, fill: S }), T({ type: 'image', x: 0, y: 0, w: 100, h: 52 }),
      T({ type: 'shape', x: 0, y: 52, w: 100, h: 1.2, fill: A }),
      tx(t[0], 5, 57, 50, 7, 3.6, 800, P0),
      tx(t[1], 5, 64, 62, 14, 7.5, 800, K),
      tx(t[2], 5, 80, 60, 14, 3.8, 400, K, { valign: 'top' }),
      tx(t[3], 72, 66, 23, 10, 3.8, 700, L, { fill: P0, radius: 6, align: 'center' }),
      T({ type: 'logo', x: 80, y: 82, w: 12, h: 12 })] }),
    // Four steps of a story or a plan along a line.
    timeline: (t, [P0, S, A, K, L]) => ({ bg: P0, els: [
      tx(t[0], 5, 7, 76, 13, 7.5, 800, L), T({ type: 'logo', x: 85, y: 6, w: 10, h: 13 }),
      T({ type: 'shape', x: 8, y: 47, w: 84, h: 0.8, fill: L, opacity: 60 }),
      ...[0, 1, 2, 3].flatMap(i => [
        T({ type: 'shape', x: 10 + i * 24, y: 44, w: 4, h: 7, fill: A, radius: 50 }),
        tx(t[1 + i * 2], 4 + i * 24, 30, 18, 11, 6, 800, A, { align: 'center' }),
        tx(t[2 + i * 2], 3 + i * 24, 55, 20, 30, 3.8, 500, L, { align: 'center', valign: 'top' })])] }),
    // Two plans or products side by side.
    compare: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      tx(t[0], 5, 5, 76, 13, 7.5, 800, L), T({ type: 'logo', x: 85, y: 4, w: 10, h: 13 }),
      ...[0, 1].flatMap(i => { const x = 5 + i * 46, o = 1 + i * 5; return [
        T({ type: 'shape', x, y: 22, w: 44, h: 70, fill: i ? P0 : S, radius: 3 }),
        tx(t[o], x + 3, 26, 38, 9, 5.5, 800, L),
        tx(t[o + 1], x + 3, 36, 38, 14, 10, 800, A),
        tx('✓ ' + t[o + 2] + '\n✓ ' + t[o + 3] + '\n✓ ' + t[o + 4], x + 3, 54, 38, 34, 4, 500, L, { valign: 'top' })]; })] }),
    // A photo in a coloured frame, with a caption.
    frame: (t, [P0, S, A, K, L]) => ({ bg: P0, els: [
      T({ type: 'shape', x: 4, y: 6, w: 64, h: 88, fill: L, radius: 1 }),
      T({ type: 'shape', x: 6, y: 9, w: 60, h: 82, fill: K }), T({ type: 'image', x: 6, y: 9, w: 60, h: 82 }),
      tx(t[0], 72, 30, 24, 30, 6.5, 800, L, { valign: 'bottom' }),
      T({ type: 'shape', x: 72, y: 62, w: 8, h: 0.8, fill: A }),
      tx(t[1], 72, 65, 24, 20, 3.8, 400, L, { valign: 'top' }),
      T({ type: 'logo', x: 84, y: 84, w: 11, h: 11 })] }),
  });
  const L = [
    // ---------- menu6 ----------
    ['m-cafe', 'food', 'menu6', ['Café menu', 'Filter coffee', '₹40', 'Masala chai', '₹30', 'Cold coffee', '₹90', 'Veg sandwich', '₹80', 'Egg puff', '₹35', 'Banana cake', '₹60', 'Freshly made all day']],
    ['m-juice', 'food', 'menu6', ['Fresh juices', 'Orange', '₹70', 'Watermelon', '₹60', 'Pineapple', '₹70', 'Mango shake', '₹90', 'Lime soda', '₹40', 'Avocado shake', '₹120', 'No added sugar on request']],
    ['m-bakery', 'food', 'menu6', ['From our oven', 'Plum cake (500 g)', '₹280', 'Croissant', '₹70', 'Garlic bread', '₹90', 'Brownie', '₹80', 'Cream bun', '₹30', 'Black forest slice', '₹110', 'Custom cakes: order a day ahead']],
    ['m-salon', 'fitness', 'menu6', ['Price list', 'Haircut', '₹300', 'Beard trim', '₹150', 'Hair colour', '₹900', 'Facial', '₹800', 'Manicure', '₹450', 'Head massage', '₹350', 'Walk in or book at the desk']],
    ['m-laundry', 'retail', 'menu6', ['Laundry rates', 'Shirt (wash & iron)', '₹40', 'Trousers', '₹45', 'Saree', '₹120', 'Bed sheet', '₹60', 'Blanket', '₹250', 'Dry clean suit', '₹450', 'Ready in 48 hours · express in 24']],
    ['m-gym', 'fitness', 'menu6', ['Membership', '1 month', '₹1,500', '3 months', '₹4,000', '6 months', '₹7,500', '12 months', '₹13,000', 'Personal trainer', '₹6,000', 'Day pass', '₹200', 'Students 10% off with ID']],
    ['m-clinic', 'health', 'menu6', ['Health packages', 'Basic check-up', '₹999', 'Diabetes care', '₹1,499', 'Heart check', '₹2,999', 'Women\'s health', '₹2,499', 'Senior citizen', '₹2,199', 'Full body', '₹4,999', 'Fasting needed · reports the same day']],
    ['m-car-service', 'auto', 'menu6', ['Service prices', 'General service', '₹2,999', 'Oil change', '₹1,499', 'Wheel alignment', '₹600', 'AC service', '₹1,800', 'Car wash', '₹400', 'Interior cleaning', '₹1,200', 'Genuine parts · free pick-up']],
    ['m-mobile', 'tech', 'menu6', ['Mobile repairs', 'Screen replacement', 'from ₹1,800', 'Battery', 'from ₹900', 'Charging port', '₹600', 'Speaker', '₹500', 'Water damage check', '₹300', 'Software update', '₹250', 'Most repairs in an hour']],
    ['m-data', 'tech', 'menu6', ['Prepaid plans', '1.5 GB/day · 28 days', '₹299', '2 GB/day · 28 days', '₹349', '2 GB/day · 56 days', '₹629', '2 GB/day · 84 days', '₹859', '3 GB/day · 84 days', '₹1,199', 'Data add-on 10 GB', '₹99', 'Ask about family plans']],
    // ---------- vsplit ----------
    ['v-newproduct', 'retail', 'vsplit', ['NEW IN STORE', 'Meet the new range', 'Lighter, faster and made to last. Try it at the demo counter.', 'Try it today']],
    ['v-restaurant', 'food', 'vsplit', ['TONIGHT', 'Live grill on the terrace', 'Fresh seafood, kebabs and music from 7 pm.', 'Book a table']],
    ['v-hotel-room', 'hotel', 'vsplit', ['UPGRADE YOUR STAY', 'Sea-view suites', 'Ask at the front desk about tonight\'s upgrade price.', 'Ask us']],
    ['v-school-trip', 'school', 'vsplit', ['STUDY TOUR', 'Class 9 trip to Munnar', 'Three days of nature, tea gardens and science. Consent forms by Friday.', 'Forms at the office']],
    ['v-factory-safety', 'factory', 'vsplit', ['SAFETY FIRST', 'Lift with your legs', 'Bend your knees, keep the load close and ask for help over 25 kg.', 'Ask your supervisor']],
    ['v-daycare', 'kids', 'vsplit', ['ADMISSIONS OPEN', 'Play school and daycare', 'Ages 1.5 to 5. Safe, happy and close to your office. 8 am to 7 pm.', 'Visit us']],
    ['v-sports-camp', 'sports', 'vsplit', ['SUMMER CAMP', 'Football, cricket and swimming', 'Two weeks for ages 6 to 16, with expert coaches.', 'Register now']],
    ['v-it-support', 'tech', 'vsplit', ['IT HELPDESK', 'Need help with your laptop?', 'Visit the helpdesk on floor 2 or raise a ticket from the intranet.', 'Floor 2']],
    ['v-hr-wellness', 'hr', 'vsplit', ['WELLNESS WEEK', 'Yoga, health checks and talks', 'All week in the training hall. Free for all staff and families.', 'Join us']],
    ['v-property', 'property', 'vsplit', ['SHOW FLAT', 'See your new home today', 'The fully furnished show flat is open on the ground floor.', 'Walk in']],
    // ---------- timeline ----------
    ['t-company', 'office', 'timeline', ['Our story', '1998', 'Started with three people in Kochi', '2008', 'First factory and 100 staff', '2018', 'Exports to 12 countries', '2026', '1,000 people and growing']],
    ['t-project', 'property', 'timeline', ['Project progress', 'Mar', 'Foundation done', 'Aug', 'Structure complete', 'Dec', 'Finishing works', 'Mar', 'Keys to owners']],
    ['t-onboarding', 'hr', 'timeline', ['Your first month', 'Day 1', 'Welcome, ID card and laptop', 'Week 1', 'Training and buddy', 'Week 2', 'First project', 'Day 30', 'Check-in with your manager']],
    ['t-admission', 'school', 'timeline', ['Admission dates', 'Jan 10', 'Forms open', 'Feb 15', 'Entrance test', 'Mar 1', 'Results', 'Apr 1', 'Classes start']],
    ['t-solar', 'energy', 'timeline', ['Your solar journey', 'Day 1', 'Free site survey', 'Day 7', 'Design and quote', 'Day 20', 'Fitting in 2 days', 'Day 45', 'Net meter and savings']],
    ['t-treatment', 'health', 'timeline', ['Your visit', 'Step 1', 'Registration at the front desk', 'Step 2', 'Nurse checks vitals', 'Step 3', 'See the doctor', 'Step 4', 'Pharmacy and billing']],
    ['t-order', 'retail', 'timeline', ['Your order', 'Today', 'Order placed', 'Tomorrow', 'Packed and shipped', 'Day 3', 'Out for delivery', 'Day 4', 'Enjoy!']],
    ['t-season', 'sports', 'timeline', ['Season 2027', 'Jan', 'Trials', 'Feb', 'League starts', 'Apr', 'Semi-finals', 'May', 'Final at home']],
    ['t-kids-growth', 'kids', 'timeline', ['Growing with us', '1.5 yrs', 'Playgroup: senses and songs', '2.5 yrs', 'Nursery: words and colours', '3.5 yrs', 'LKG: letters and numbers', '4.5 yrs', 'UKG: ready for school']],
    ['t-warehouse', 'factory', 'timeline', ['How a parcel moves', 'In', 'Received and scanned', 'Store', 'Put away in its bin', 'Pick', 'Picked and packed', 'Out', 'Loaded and dispatched']],
    // ---------- compare ----------
    ['c-gym', 'fitness', 'compare', ['Choose your plan', 'Basic', '₹1,500 / month', 'Gym floor', 'Locker', 'Open 5 am – 11 pm', 'Premium', '₹2,500 / month', 'All classes', 'Steam and pool', 'Diet plan']],
    ['c-broadband', 'tech', 'compare', ['Home broadband', '100 Mbps', '₹599 / month', 'Unlimited data', 'Free router', 'Fitted in 48 hours', '300 Mbps', '₹999 / month', 'Unlimited data', 'Wi-Fi 6 router', 'OTT apps included']],
    ['c-insurance', 'finance', 'compare', ['Health cover', 'Family Basic', '₹9,800 / year', '₹5 lakh cover', 'Cashless in 5,000 hospitals', 'No room rent limit', 'Family Plus', '₹14,500 / year', '₹10 lakh cover', 'Free yearly check-up', 'Maternity cover']],
    ['c-solar', 'energy', 'compare', ['Which system?', 'On-grid 3 kW', '₹1.4 lakh*', 'Lowest price', 'Subsidy eligible', 'Sells extra power', 'Hybrid 3 kW', '₹2.3 lakh*', 'Battery backup', 'Works in power cuts', 'Subsidy eligible']],
    ['c-course', 'school', 'compare', ['Two ways to learn', 'Weekday batch', '₹18,000', 'Mon–Fri 6–8 pm', '3 months', 'Placement help', 'Weekend batch', '₹20,000', 'Sat–Sun 9–1', '4 months', 'Placement help']],
    ['c-room', 'hotel', 'compare', ['Our rooms', 'Deluxe', '₹4,500 / night', 'Queen bed', 'City view', 'Breakfast', 'Suite', '₹8,500 / night', 'King bed and lounge', 'Sea view', 'Breakfast and dinner']],
    ['c-car', 'auto', 'compare', ['Petrol or electric?', 'Petrol', '₹9.8 lakh', '18 km/l', '₹6 per km', 'Fill up anywhere', 'Electric', '₹12.5 lakh', '450 km a charge', '₹1 per km', 'Home charger free']],
    ['c-account', 'finance', 'compare', ['Savings accounts', 'Regular', 'Zero balance', '3% interest', 'Free debit card', 'Mobile banking', 'Premium', '₹25,000 average', '4% interest', 'Free locker', 'Lounge access card']],
    ['c-membership', 'sports', 'compare', ['Club membership', 'Individual', '₹12,000 / year', 'Pool and courts', 'Clubhouse', 'Guest passes: 2', 'Family', '₹20,000 / year', 'Up to 4 people', 'Kids coaching 20% off', 'Guest passes: 6']],
    // ---------- frame ----------
    ['f-team', 'hr', 'frame', ['Team of the month', 'Customer Care, for 98% happy customers in November.']],
    ['f-event', 'events', 'frame', ['Annual day 2026', 'Thank you for a wonderful evening together.']],
    ['f-product', 'retail', 'frame', ['Handmade in Kerala', 'Every piece is made by local artisans.']],
    ['f-dish', 'food', 'frame', ['Today\'s special', 'Karimeen pollichathu, slow-cooked in banana leaf.']],
    ['f-champion', 'sports', 'frame', ['Champions!', 'Our under-16 team won the district cup.']],
    ['f-history', 'office', 'frame', ['Where it began', 'Our first shop on MG Road, 1998.']],
    ['f-artwork', 'kids', 'frame', ['Little artists', 'Paintings by our play school children.']],
    ['f-property', 'property', 'frame', ['Life by the lake', 'Villas with a private garden and a lake view.']],
    ['f-volunteer', 'hr', 'frame', ['Thank you, volunteers', '120 colleagues planted 2,000 trees this year.']],
    // ---------- hero ----------
    ['h-hr-hiring', 'hr', 'hero', ['WE ARE HIRING', 'Refer a friend', 'Earn ₹25,000 for every friend who joins and stays 6 months.', 'See open jobs']],
    ['h-kids-party', 'kids', 'hero', ['BIRTHDAY PARTIES', 'Party in the play zone', 'Games, cake and a host for up to 20 kids. Book two weeks ahead.', 'Ask at the desk']],
    ['h-sports-turf', 'sports', 'hero', ['BOOK THE TURF', 'Football under lights', '5-a-side and 7-a-side, open till midnight.', '₹1,200 an hour']],
    ['h-factory-quality', 'factory', 'hero', ['QUALITY', 'Right first time', 'Check every part before it leaves your station.', 'Zero defects']],
    ['h-tech-5g', 'tech', 'hero', ['5G IS HERE', 'Faster than ever', 'Upgrade your SIM free at the counter. Same number, new speed.', 'Upgrade now']],
    ['h-auto-insure', 'auto', 'hero', ['RENEW TODAY', 'Car insurance in 5 minutes', 'Zero-depreciation cover and cashless repairs.', 'Ask our advisor']],
    // ---------- center ----------
    ['ce-hr-welcome', 'hr', 'center', ['Welcome to the team', 'Say hello to our new colleagues this week', 'Find them in the café at 4 pm']],
    ['ce-kids-safety', 'kids', 'center', ['Safe pick-up', 'Children are handed over only to listed adults', 'Please show your pick-up card']],
    ['ce-factory-target', 'factory', 'center', ['This week\'s target', '12,000 units with zero accidents', 'We can do it together']],
    ['ce-sports-match', 'sports', 'center', ['Match day', 'Kochi FC vs Calicut United · 7:30 pm', 'Watch it live on the big screen']],
    ['ce-tech-wifi', 'tech', 'center', ['Free Wi-Fi', 'Network: Guest · ask for the code', 'Please do not share it outside']],
    ['ce-thanks', 'events', 'center', ['Thank you for coming', 'Have a safe journey home', 'See you next year']],
    // ---------- list ----------
    ['l-hr-holidays', 'hr', 'list', ['Holidays this quarter', 'Republic Day', '26 Jan', '', 'Mahashivratri', '26 Feb', '', 'Holi', '14 Mar', '', 'Plan your leave early']],
    ['l-kids-fees', 'kids', 'list', ['Daycare fees', 'Half day', '₹4,500', 'per month', 'Full day', '₹7,500', 'per month', 'Evening care', '₹2,500', 'per month', 'Siblings get 10% off']],
    ['l-sports-fixtures', 'sports', 'list', ['Fixtures', 'U-12 vs St. Mary\'s', 'Sat 9 am', 'Ground A', 'U-16 vs City Club', 'Sat 4 pm', 'Ground B', 'Seniors vs Port FC', 'Sun 5 pm', 'Main ground', 'Come and cheer!']],
    ['l-factory-shifts', 'factory', 'list', ['Shift timings', 'Shift A', '06:00', 'to 14:00', 'Shift B', '14:00', 'to 22:00', 'Shift C', '22:00', 'to 06:00', 'Bus leaves the gate 15 minutes after each shift']],
    ['l-tech-plans', 'tech', 'list', ['Top-up offers', 'Talktime 100', '₹100', '', 'Data 5 GB', '₹49', '1 day', 'Unlimited calls', '₹179', '28 days', 'Recharge at the counter or the app']],
    ['l-exchange', 'finance', 'list', ['Exchange rates', 'US dollar', '₹83.40', 'buy', 'UAE dirham', '₹22.70', 'buy', 'Saudi riyal', '₹22.20', 'buy', 'Rates change through the day']],
    // ---------- notice ----------
    ['n-hr-policy', 'hr', 'notice', ['HR', 'New leave policy from 1 January', 'Read it on the intranet. Ask your HR partner if you have questions.']],
    ['n-kids-holiday', 'kids', 'notice', ['NOTICE', 'Closed on Christmas Day', 'Daycare is closed on 25 December and open as usual on 26 December.']],
    ['n-factory-maint', 'factory', 'notice', ['MAINTENANCE', 'Line 3 stopped on Sunday', 'Planned maintenance from 6 am to 6 pm. Line 3 staff join Line 1.']],
    ['n-sports-rain', 'sports', 'notice', ['UPDATE', 'Today\'s matches moved', 'Due to rain, matches move to the indoor hall at the same times.']],
    ['n-tech-outage', 'tech', 'notice', ['IT', 'Email maintenance tonight', 'Email may be slow from 11 pm to 1 am while we upgrade the servers.']],
    ['n-water', 'public', 'notice', ['WATER SUPPLY', 'No water on Thursday', 'Supply stops from 9 am to 5 pm for pipe repairs. Please store water.']],
    // ---------- big ----------
    ['b-hr-days', 'hr', 'big', ['Days to our annual day', '12', 'Rehearsals every Friday']],
    ['b-kids-age', 'kids', 'big', ['Play zone for ages', '2–12', 'Socks please!']],
    ['b-factory-safe', 'factory', 'big', ['Days without an accident', '245', 'Let\'s reach 365']],
    ['b-sports-score', 'sports', 'big', ['Final score', '3 – 1', 'Champions!']],
    ['b-tech-speed', 'tech', 'big', ['Up to', '1 Gbps', 'Fibre to your home']],
    ['b-fd-rate', 'finance', 'big', ['Senior citizen FD', '8.1%', 'For 2 years']],
    // ---------- two ----------
    ['tw-hr-benefits', 'hr', 'two', ['Your benefits', 'Health cover', 'You and your family, from day one, up to ₹5 lakh.', 'Learning', '₹20,000 a year for courses and books.']],
    ['tw-kids-day', 'kids', 'two', ['A day with us', 'Morning', 'Circle time, stories, art and outdoor play.', 'Afternoon', 'Lunch, nap, music and pick-up from 4 pm.']],
    ['tw-factory-ppe', 'factory', 'two', ['Before you start', 'Wear', 'Helmet, safety shoes, gloves and ear plugs.', 'Check', 'Guards in place, area clean, tools in good repair.']],
    ['tw-sports-train', 'sports', 'two', ['Training times', 'Juniors', 'Mon, Wed, Fri · 4 to 6 pm.', 'Seniors', 'Tue, Thu, Sat · 6 to 8 pm.']],
    ['tw-tech-security', 'tech', 'two', ['Stay safe online', 'Passwords', 'Long, unique and never shared. Use the password manager.', 'Emails', 'Do not click links you did not expect. Report them to IT.']],
    ['tw-clinic-hours', 'health', 'two', ['Clinic hours', 'Weekdays', '8 am to 8 pm, walk in or book.', 'Sundays', '9 am to 1 pm, emergencies any time.']],
    // ---------- poster ----------
    ['p-hr-blood', 'hr', 'poster', ['GIVE BLOOD', 'Donation camp on Friday', 'Training hall, 9 am to 3 pm. Scan to book your slot.']],
    ['p-kids-admission', 'kids', 'poster', ['ADMISSIONS', 'Play school 2027', 'Ages 1.5 to 5. Scan to book a visit.']],
    ['p-sports-join', 'sports', 'poster', ['JOIN THE CLUB', 'Swimming for all ages', 'Lessons every evening. Scan for the timetable.']],
    ['p-tech-app', 'tech', 'poster', ['GET THE APP', 'Pay bills in seconds', 'Scan to download and get ₹50 cashback.']],
    ['p-factory-ideas', 'factory', 'poster', ['YOUR IDEAS', 'Make work better', 'Scan to send an idea. The best one each month wins a prize.']],
    ['p-food-delivery', 'food', 'poster', ['DELIVERY', 'Free delivery today', 'On orders over ₹300. Scan to order.']],
    // ---------- split ----------
    ['s-hr-training', 'hr', 'split', ['LEARNING', 'Excel for everyone', 'Two-hour sessions every Wednesday, beginners welcome.', 'Sign up']],
    ['s-kids-swim', 'kids', 'split', ['SWIM SCHOOL', 'Learn to swim this summer', 'Small groups, warm pool and certified coaches.', 'Book a trial']],
    ['s-sports-academy', 'sports', 'split', ['ACADEMY', 'Cricket coaching', 'Batting, bowling and fitness with former state players.', 'Join now']],
    ['s-factory-lean', 'factory', 'split', ['5S', 'A place for everything', 'Sort, set, shine, standardise and sustain. Start with your desk.', 'Ask the 5S team']],
    ['s-tech-cloud', 'tech', 'split', ['CLOUD', 'Your files, everywhere', 'Move to the new cloud drive by the end of the month.', 'How to move']],
    ['s-bank-locker', 'finance', 'split', ['SAFE DEPOSIT', 'Lockers available', 'Small, medium and large lockers at this branch.', 'Ask at counter 3']],
    // ---------- banner ----------
    ['bn-hr-congrats', 'hr', 'banner', ['Congratulations, class of 2026', 'Our graduate trainees completed their programme']],
    ['bn-kids-art', 'kids', 'banner', ['Art week', 'Little hands, big ideas']],
    ['bn-sports-final', 'sports', 'banner', ['Final this Sunday', 'Get your tickets at the club house']],
    ['bn-factory-milestone', 'factory', 'banner', ['One million units', 'Thank you to every team on every shift']],
    ['bn-tech-launch', 'tech', 'banner', ['The new phone is here', 'Pre-book today and get free earbuds']],
    ['bn-temple', 'faith', 'banner', ['Mandala season', 'Special poojas every morning']],
    // ---------- stats ----------
    ['st-hr-survey', 'hr', 'stats', ['Your voice: staff survey', '86%', 'took part', '4.2', 'out of 5 happiness', '312', 'ideas shared', 'Thank you · actions on the intranet']],
    ['st-kids', 'kids', 'stats', ['Our play school', '120', 'happy children', '1 : 8', 'teacher to child', '12', 'years caring', 'CCTV for parents on the app']],
    ['st-sports', 'sports', 'stats', ['This season', '18', 'matches won', '54', 'goals scored', '2', 'trophies', 'Thank you, fans!']],
    ['st-factory-oee', 'factory', 'stats', ['Plant today', '87%', 'OEE', '99.2%', 'first-pass yield', '0', 'accidents', 'Updated every hour']],
    ['st-tech-network', 'tech', 'stats', ['Our network', '99.9%', 'uptime', '2,400', 'towers', '4G + 5G', 'in every district', 'Report a problem: 198']],
    ['st-ngo', 'events', 'stats', ['Your gifts at work', '5,000', 'meals served', '300', 'children in school', '45', 'villages reached', 'Thank you for giving']],
    // ---------- quote ----------
    ['q-hr', 'hr', 'quote', ['Great things in business are never done by one person.', 'Steve Jobs', 'Co-founder, Apple']],
    ['q-kids', 'kids', 'quote', ['Play is the highest form of research.', 'Albert Einstein', '']],
    ['q-sports', 'sports', 'quote', ['Hard work beats talent when talent doesn\'t work hard.', 'Tim Notke', 'Coach']],
    ['q-factory', 'factory', 'quote', ['Quality is never an accident; it is always the result of intelligent effort.', 'John Ruskin', '']],
    ['q-tech', 'tech', 'quote', ['The best way to predict the future is to invent it.', 'Alan Kay', 'Computer scientist']],
    ['q-teacher', 'school', 'quote', ['Tell me and I forget. Teach me and I remember. Involve me and I learn.', 'Benjamin Franklin', '']],
    // ---------- agenda ----------
    ['a-hr-induction', 'hr', 'agenda', ['Induction day', '09:30', 'Welcome and coffee', '10:00', 'Our company and values', '11:30', 'HR, payroll and benefits', '14:00', 'IT set-up and tour']],
    ['a-kids-day', 'kids', 'agenda', ['Today at play school', '09:00', 'Circle time', '10:30', 'Garden play', '12:00', 'Lunch and nap', '15:00', 'Music and dance']],
    ['a-sports-meet', 'sports', 'agenda', ['Sports meet', '08:00', 'March past', '09:00', '100 m heats', '11:00', 'Long jump', '15:00', 'Relays and prizes']],
    ['a-factory-day', 'factory', 'agenda', ['Plant visit', '10:00', 'Safety briefing', '10:30', 'Production lines', '12:00', 'Quality lab', '13:00', 'Lunch with the team']],
    ['a-tech-webinar', 'tech', 'agenda', ['Tech talks', '16:00', 'AI at work', '16:30', 'Cyber security basics', '17:00', 'Cloud costs', '17:30', 'Q&A and snacks']],
    ['a-temple-pooja', 'faith', 'agenda', ['Pooja timings', '05:00', 'Nirmalyam', '06:30', 'Usha pooja', '12:00', 'Ucha pooja', '18:30', 'Deeparadhana']],
    // ---------- grid4 ----------
    ['g-hr-contacts', 'hr', 'grid4', ['Who to call', 'HR', 'Ext. 210 · hr@company.com', 'IT', 'Ext. 300 · helpdesk on the intranet', 'Security', 'Ext. 100 · day and night', 'Facilities', 'Ext. 150 · repairs and rooms']],
    ['g-kids-bring', 'kids', 'grid4', ['Please bring', 'Spare clothes', 'One set in a labelled bag.', 'Water bottle', 'Filled, with your child\'s name.', 'Lunch box', 'Healthy food, no nuts.', 'Hat', 'For outdoor play.']],
    ['g-sports-facilities', 'sports', 'grid4', ['At the club', 'Pool', '6 am to 9 pm.', 'Courts', 'Badminton and tennis, book ahead.', 'Gym', 'For members, 5 am to 11 pm.', 'Café', 'Snacks and juices all day.']],
    ['g-factory-zones', 'factory', 'grid4', ['Plant zones', 'Zone A', 'Raw materials · forklifts only.', 'Zone B', 'Production · PPE needed.', 'Zone C', 'Packing and dispatch.', 'Zone D', 'Offices and canteen.']],
    ['g-tech-services', 'tech', 'grid4', ['We can help with', 'New SIM', 'In 10 minutes with your ID.', 'Broadband', 'Fitted in 48 hours.', 'Repairs', 'Phones and laptops.', 'Bills', 'Pay here or on the app.']],
    ['g-pharmacy', 'health', 'grid4', ['At our pharmacy', 'Prescriptions', 'Ready while you wait.', 'Home delivery', 'Free over ₹500.', 'BP and sugar', 'Free checks on Saturdays.', 'Open late', 'Till 11 pm every day.']],
    // ---------- steps ----------
    ['sp-hr-leave', 'hr', 'steps', ['How to apply for leave', 'Open the HR app', 'Choose the dates and type', 'Your manager approves it', 'Apply at least a week ahead']],
    ['sp-kids-pickup', 'kids', 'steps', ['Pick-up in 3 steps', 'Show your pick-up card', 'We bring your child to the gate', 'Sign the register', 'Pick-up from 4 to 7 pm']],
    ['sp-sports-book', 'sports', 'steps', ['Book a court', 'Open the club app', 'Pick a court and time', 'Pay and get your code', 'Cancel up to 4 hours before']],
    ['sp-factory-loto', 'factory', 'steps', ['Lock out, tag out', 'Switch off and isolate the power', 'Lock and tag the switch', 'Test that it is dead before work', 'Never remove someone else\'s lock']],
    ['sp-tech-reset', 'tech', 'steps', ['Forgot your password?', 'Go to the sign-in page', 'Choose "Forgot password"', 'Follow the link sent to your phone', 'Never share codes with anyone']],
    ['sp-fire', 'safety', 'steps', ['If you hear the fire alarm', 'Stop work and leave by the nearest exit', 'Do not use the lifts', 'Go to the assembly point', 'Wait for the all-clear']],
    // ---------- date ----------
    ['d-hr-townhall', 'hr', 'date', ['TOWN HALL', '15', 'JAN', 'Quarterly town hall', 'Results, plans and Q&A with the leadership team. Main hall, 4 pm.']],
    ['d-kids-ptm', 'kids', 'date', ['PARENTS', '20', 'DEC', 'Parent-teacher meeting', 'Meet the teachers from 10 am to 1 pm. Book a slot at the office.']],
    ['d-sports-tourney', 'sports', 'date', ['TOURNAMENT', '05', 'FEB', 'Inter-club badminton', 'Singles and doubles. Entries close on 30 January.']],
    ['d-factory-audit', 'factory', 'date', ['AUDIT', '28', 'JAN', 'ISO 9001 audit', 'Keep your work area and records ready. Thank you for your effort.']],
    ['d-tech-launch', 'tech', 'date', ['LAUNCH', '10', 'MAR', 'New intranet goes live', 'Training sessions every afternoon the week before.']],
    ['d-temple-fest', 'faith', 'date', ['UTSAVAM', '12', 'APR', 'Temple festival begins', 'Ten days of poojas, music and processions. All are welcome.']],
    // ---------- tall ----------
    ['tl-hr-fitness', 'hr', 'tall', ['STAFF CHALLENGE', '10,000 steps a day', 'Join the December step challenge. Prizes for the top three teams.', 'Sign up at HR']],
    ['tl-kids-summer', 'kids', 'tall', ['SUMMER CLUB', 'Art, dance and science', 'Fun mornings for ages 4 to 10, all of April and May.', 'Book now']],
    ['tl-sports-yoga', 'sports', 'tall', ['YOGA', 'Morning yoga on the lawn', 'Every day at 6:30 am. Mats provided.', 'Free for members']],
    ['tl-factory-hiring', 'factory', 'tall', ['JOBS', 'Machine operators wanted', 'ITI or diploma, day and night shifts, bus and canteen.', 'Apply at the gate']],
    ['tl-tech-sale', 'tech', 'tall', ['LAPTOP SALE', 'Up to 25% off', 'Student laptops from ₹32,990 with free bag and mouse.', 'Ask our staff']],
    ['tl-bank-loan', 'finance', 'tall', ['EDUCATION LOAN', 'Study in India or abroad', 'Up to ₹40 lakh, low interest, easy repayment after the course.', 'Meet our manager']],
    // ---------- warn ----------
    ['w-hr-badge', 'hr', 'warn', ['SECURITY', 'Wear your ID badge', 'Badges must be visible at all times. Report tailgating to security.']],
    ['w-kids-gate', 'kids', 'warn', ['PLEASE NOTE', 'Close the gate behind you', 'Little ones are quick. Make sure the gate clicks shut.']],
    ['w-sports-pool', 'sports', 'warn', ['POOL RULES', 'No diving in the shallow end', 'Children under 12 must be with an adult. Shower before you swim.']],
    ['w-factory-forklift', 'factory', 'warn', ['DANGER', 'Forklifts operating', 'Stay in the walkways. Make eye contact with drivers before crossing.']],
    ['w-tech-server', 'tech', 'warn', ['RESTRICTED', 'Server room', 'Authorised IT staff only. No food or drink inside.']],
    ['w-hot', 'safety', 'warn', ['CAUTION', 'Hot surface', 'Do not touch. Wear heat-resistant gloves.']],
  ];
  function more(b) {
    b = Object.assign({}, HSDesign.BRAND0, b || {}); const cols = b.colors.concat(HSDesign.BRAND0.colors.slice(b.colors.length));
    return L.filter(([, , shape]) => P[shape]).map(([key, cat, shape, t]) => {
      const d = Object.assign({ w: 1920, h: 1080, bgSrc: '', bgDim: 0 }, P[shape](t, cols));
      const name = ['stats', 'agenda', 'grid4', 'steps', 'banner', 'menu6', 'timeline', 'compare', 'list', 'two', 'center'].includes(shape) ? t[0] : shape === 'frame' ? t[0] : shape === 'quote' ? '“' + t[0].slice(0, 34) + (t[0].length > 34 ? '…' : '') + '”' : shape === 'date' ? t[3] + ' · ' + t[1] + ' ' + t[2] : shape === 'big' ? t[0] + ' · ' + t[1] : t[1];
      return { id: 'y-' + key, cat, lang: 'en', name, d };
    });
  }
  HSDesign.templates = (b, lang) => lang ? prev(b, lang).concat(lang === 'en' ? more(b) : []) : prev(b);
  HSDesign.r4Count = L.length;
})();
