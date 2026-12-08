-- 공정 구역 좌표(공장 좌표계, 단위 m): x 0~400 을 100m 씩 4개 공정, y 0~50
UPDATE zone SET polygon = '[[0,0],[100,0],[100,50],[0,50]]'::jsonb WHERE zone_id = 'Z-BODY';
UPDATE zone SET polygon = '[[100,0],[200,0],[200,50],[100,50]]'::jsonb WHERE zone_id = 'Z-PAINT';
UPDATE zone SET polygon = '[[200,0],[300,0],[300,50],[200,50]]'::jsonb WHERE zone_id = 'Z-TRIM';
UPDATE zone SET polygon = '[[300,0],[400,0],[400,50],[300,50]]'::jsonb WHERE zone_id = 'Z-INSP';

INSERT INTO reader (reader_id, ip, port, zone_id) VALUES
    ('RD-01', '127.0.0.1', 0, 'Z-BODY'),
    ('RD-02', '127.0.0.1', 0, 'Z-PAINT'),
    ('RD-03', '127.0.0.1', 0, 'Z-TRIM'),
    ('RD-04', '127.0.0.1', 0, 'Z-INSP');
