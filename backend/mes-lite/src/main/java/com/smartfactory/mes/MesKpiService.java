package com.smartfactory.mes;

import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** 개선 효과 측정용 KPI: 공정 체류시간, 검사 품질(직행률/불량률/수리 리드타임). */
@Service
@Transactional(transactionManager = MesService.TX, readOnly = true)
public class MesKpiService {

    /** 공정별 체류시간(초). Out 시각 기준 기간에 완료된 실적으로 계산한다. */
    public record DwellStat(String processCode, int count, double avgSeconds, double p95Seconds, double maxSeconds) {
    }

    /**
     * @param inspected        기간 내 검사 완료 건수 (재검사 포함)
     * @param ngCount          그중 NG 건수
     * @param ngRate           NG 비율 (0~1)
     * @param firstPassVehicles 기간 내 처음 검사를 마친 차량 수
     * @param firstPassYield   첫 검사에서 OK 인 비율 (직행률, 0~1)
     * @param defects          기간 내 등록된 결함 수
     * @param repaired         그중 수리 완료 수
     * @param avgRepairMinutes 수리 완료 결함의 평균 리드타임(분)
     * @param defectsByCode    결함코드별 건수
     */
    public record QualityKpi(int inspected, int ngCount, double ngRate, int firstPassVehicles, double firstPassYield,
                             int defects, int repaired, double avgRepairMinutes, Map<String, Long> defectsByCode) {
    }

    private final ProcessResultRepository results;
    private final ProcessMasterRepository processes;
    private final DefectRepository defects;

    public MesKpiService(ProcessResultRepository results, ProcessMasterRepository processes, DefectRepository defects) {
        this.results = results;
        this.processes = processes;
        this.defects = defects;
    }

    public List<DwellStat> dwell(Instant from, Instant to) {
        Map<String, Integer> seq = processes.findAll().stream()
                .collect(Collectors.toMap(ProcessMaster::getProcessCode, ProcessMaster::getSeq));
        Map<String, List<Double>> byProcess = new TreeMap<>(
                Comparator.comparing((String p) -> seq.getOrDefault(p, Integer.MAX_VALUE)).thenComparing(p -> p));
        for (ProcessResult r : results.findByOutTimeGreaterThanEqualAndOutTimeLessThanOrderByOutTime(from, to)) {
            byProcess.computeIfAbsent(r.getProcessCode(), k -> new ArrayList<>())
                    .add(Duration.between(r.getInTime(), r.getOutTime()).toMillis() / 1000.0);
        }
        List<DwellStat> stats = new ArrayList<>();
        byProcess.forEach((process, values) -> {
            values.sort(null);
            double avg = values.stream().mapToDouble(Double::doubleValue).average().orElse(0);
            stats.add(new DwellStat(process, values.size(), round(avg), round(percentile(values, 0.95)),
                    round(values.get(values.size() - 1))));
        });
        return stats;
    }

    public QualityKpi quality(Instant from, Instant to) {
        List<ProcessResult> inspections = results.findByOutTimeGreaterThanEqualAndOutTimeLessThanOrderByOutTime(from, to)
                .stream().filter(r -> MesService.INSPECTION.equals(r.getProcessCode())).toList();
        int ng = (int) inspections.stream().filter(r -> MesService.RESULT_NG.equals(r.getResult())).count();

        int firstPass = 0;
        int firstPassOk = 0;
        for (String vin : inspections.stream().map(ProcessResult::getVin).distinct().toList()) {
            ProcessResult first = results.findByVinAndProcessCodeAndOutTimeIsNotNullOrderByInTime(vin, MesService.INSPECTION)
                    .getFirst();
            if (!first.getOutTime().isBefore(from) && first.getOutTime().isBefore(to)) {
                firstPass++;
                if (MesService.RESULT_OK.equals(first.getResult())) {
                    firstPassOk++;
                }
            }
        }

        List<Defect> found = defects.findByDetectedAtGreaterThanEqualAndDetectedAtLessThanOrderByDefectId(from, to);
        List<Defect> repaired = found.stream().filter(d -> d.getStatus() == Defect.Status.REPAIRED).toList();
        double avgRepair = repaired.stream()
                .mapToDouble(d -> Duration.between(d.getDetectedAt(), d.getRepairedAt()).toMillis() / 60000.0)
                .average().orElse(0);
        Map<String, Long> byCode = found.stream()
                .collect(Collectors.groupingBy(Defect::getDefectCode, LinkedHashMap::new, Collectors.counting()));

        return new QualityKpi(inspections.size(), ng, ratio(ng, inspections.size()), firstPass,
                ratio(firstPassOk, firstPass), found.size(), repaired.size(), round(avgRepair), byCode);
    }

    /** nearest-rank 방식 백분위 (정렬된 값) */
    static double percentile(List<Double> sorted, double p) {
        if (sorted.isEmpty()) {
            return 0;
        }
        int rank = (int) Math.ceil(p * sorted.size());
        return sorted.get(Math.max(0, rank - 1));
    }

    private static double ratio(int a, int b) {
        return b == 0 ? 0 : round((double) a / b);
    }

    private static double round(double v) {
        return Math.round(v * 1000) / 1000.0;
    }
}
