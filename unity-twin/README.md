# unity-twin – 공장 디지털트윈 (Unity 3D)

> **상태: C# 스크립트 뼈대. Unity 에디터에서 빌드·실행 검증은 하지 않았습니다.**

core-api WebSocket(STOMP `/ws`)의 `/topic/locations`, `/topic/equipments`를 구독해 차량 위치와 설비 상태를 3D 공장 맵에 표시합니다.

## 구성
| 파일 | 역할 |
|---|---|
| `Assets/Scripts/StompClient.cs` | NativeWebSocket 위에 최소 STOMP 1.2(CONNECT/SUBSCRIBE/MESSAGE) 구현 |
| `Assets/Scripts/FactoryTwin.cs` | 메시지를 받아 차량 마커 생성·이동, 설비 색상 변경 |
| `Assets/Scripts/VehicleMarker.cs` | 차량 마커 보간 이동, VIN 라벨 |

## 사용
1. Unity 2022.3 LTS 이상, 패키지 매니저에서 Git URL `https://github.com/endel/NativeWebSocket.git#upm` 추가
2. 빈 GameObject에 `FactoryTwin` 추가, `vehiclePrefab`(VehicleMarker 포함)과 설비 오브젝트(이름 = equipId) 연결
3. `serverUrl`을 `ws://localhost:8080/ws`로 설정하고 실행

좌표계: 서버 좌표(x 0~400m, y 0~50m)를 Unity (x, 0, y) 평면에 `scale` 배율로 매핑합니다. 공정 구역 BODY(0~100), PAINT(100~200), TRIM(200~300), INSP(300~400).
