-- 수리 구역: 검사 구역(x 300~400) 아래쪽 우회 구간, 수리장 리더 RD-05
INSERT INTO zone (zone_id, process_code, name, polygon) VALUES
    ('Z-REPAIR', 'REPAIR', '수리', '[[300,50],[400,50],[400,80],[300,80]]'::jsonb);

INSERT INTO reader (reader_id, ip, port, zone_id) VALUES ('RD-05', '127.0.0.1', 0, 'Z-REPAIR');
