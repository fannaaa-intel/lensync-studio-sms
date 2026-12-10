-- =====================================================================================
-- LenSync · seed.sql · Sprint 1 · PLAN.md §6.3
-- Starting price list taken from the thesis prototype. The studio confirms or edits it in
-- Services (Sprint 2). Safe to run again: INSERT IGNORE skips names that already exist.
-- No users, studio profile or hours here: the first-run setup wizard creates those.
-- =====================================================================================

USE lensync_sms_db;

-- @@TABLES

INSERT IGNORE INTO packages (name, category, base_price, duration_min, pax_included, pax_max, backdrops_included, prints_included, enhanced_photos, raw_softcopy, description, is_active) VALUES
  ('Student Promo',    'Promo',  200.00, 10, 1, NULL, 1, 0,  0, 1, '10-minute solo session for students. Bring a valid school ID.', 1),
  ('Birthday Treat',   'Solo',   250.00, 15, 1, NULL, 1, 0,  0, 1, '15-minute solo session in your birthday month.', 1),
  ('Self-Love / Solo', 'Solo',   300.00, 15, 1, NULL, 1, 1, 10, 1, '15-minute solo session with unlimited shots.', 1),
  ('Soulmate / BFF',   'Group',  450.00, 20, 2, NULL, 1, 0,  0, 1, '20-minute session for two.', 1),
  ('Kiddie Shoot',     'Kids',   450.00, 20, 3, NULL, 1, 0,  0, 1, '20-minute session for kids, up to 3.', 1),
  ('Besties / Trio',   'Group',  550.00, 25, 3, NULL, 1, 0,  0, 1, '25-minute session for three.', 1),
  ('Family / Barkada', 'Family', 800.00, 30, 4, 6,    1, 0,  0, 1, '30-minute session for 4 to 6 people.', 1);

INSERT IGNORE INTO addons (name, unit_label, price, extra_min, is_active) VALUES
  ('Additional 5 minutes',           'block',  50.00,  5, 1),
  ('Additional 10 minutes',          'block', 100.00, 10, 1),
  ('Additional pax',                 'person', 100.00, 0, 1),
  ('Additional pet',                 'pet',    50.00,  0, 1),
  ('Additional backdrop',            'backdrop', 100.00, 0, 1),
  ('Additional photo print',         'print',  30.00,  0, 1),
  ('Polaroid/Instax print (10 pcs)', 'pack',   75.00,  0, 1);
