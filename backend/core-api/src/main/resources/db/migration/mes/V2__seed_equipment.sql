-- 공정별 설비 (PLC 시뮬레이터 Modbus unit-id 1~4)
INSERT INTO equipment (equip_id, process_code, plc_ip, register_map, status) VALUES
    ('EQ-BODY-01', 'BODY', '127.0.0.1', '{"unitId":1,"state":40001,"counterHigh":40002,"counterLow":40003}', 'STOP'),
    ('EQ-PAINT-01', 'PAINT', '127.0.0.1', '{"unitId":2,"state":40001,"counterHigh":40002,"counterLow":40003}', 'STOP'),
    ('EQ-TRIM-01', 'TRIM', '127.0.0.1', '{"unitId":3,"state":40001,"counterHigh":40002,"counterLow":40003}', 'STOP'),
    ('EQ-INSP-01', 'INSP', '127.0.0.1', '{"unitId":4,"state":40001,"counterHigh":40002,"counterLow":40003}', 'STOP');
