package com.smartfactory.eai;

import java.util.Set;
import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param erpEndpoint      ERP 실적 수신 URL
 * @param erpProcessCodes  ERP 로 송신할 공정 (완성 실적 = 최종 공정)
 * @param outboundDir      MES 아카이브용 XML 파일 출력 경로 (SFTP Mock)
 * @param mockErpFailRate  Mock ERP 실패 확률(0.0~1.0) - 장애/재전송 시연용
 * @param inboundApiKey    ERP → EAI 인바운드 호출 인증 키 (X-API-KEY 헤더)
 * @param inboundUrl       Mock ERP 가 작업지시를 push 할 인바운드 URL
 */
@ConfigurationProperties("app.eai")
public record EaiProperties(String erpEndpoint, Set<String> erpProcessCodes, String outboundDir, double mockErpFailRate,
                            String inboundApiKey, String inboundUrl) {
}
