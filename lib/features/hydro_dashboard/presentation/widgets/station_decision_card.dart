import 'package:flutter/material.dart';
import 'package:hydropinn_flutter_web/core/constants/app_colors.dart';
import 'package:hydropinn_flutter_web/features/hydro_dashboard/data/services/hydro_ai_api.dart';

class StationDecisionCard extends StatefulWidget {
  final HydroColors colors;
  final String lang;
  const StationDecisionCard({super.key, required this.colors, required this.lang});

  @override
  State<StationDecisionCard> createState() => _StationDecisionCardState();
}

class _StationDecisionCardState extends State<StationDecisionCard> {
  final _name = TextEditingController();
  final _api = HydroAiApi();
  Map<String, dynamic>? _result;
  double? _pendingLatitude;
  double? _pendingLongitude;
  String? _error;
  bool _loading = false;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _lookup() async {
    if (_name.text.trim().isEmpty) {
      setState(() => _error = widget.lang == 'ar'
          ? 'أدخل اسم المحطة أولاً.'
          : 'Enter a station name first.');
      return;
    }
    setState(() {
      _loading = true;
      _error = null;
      _result = null;
      _pendingLatitude = null;
      _pendingLongitude = null;
    });
    try {
      final query = _name.text.trim();
      final coordinates = query.split(',');
      final Map<String, dynamic> value;
      if (coordinates.length == 2) {
        final latitude = double.tryParse(coordinates[0].trim());
        final longitude = double.tryParse(coordinates[1].trim());
        if (latitude == null || longitude == null) {
          throw HydroAiApiException('Coordinates must be latitude, longitude');
        }
        value = await _api.lookupCoordinates(latitude, longitude);
        if (value['status'] == 'confirmation_required') {
          if (mounted) {
            setState(() {
              _pendingLatitude = latitude;
              _pendingLongitude = longitude;
              _result = value;
            });
          }
          return;
        }
      } else {
        value = await _api.lookupStation(query);
      }
      if (mounted) setState(() => _result = value);
    } on HydroAiApiException catch (error) {
      if (mounted) setState(() => _error = error.message);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _confirmNearest() async {
    final latitude = _pendingLatitude;
    final longitude = _pendingLongitude;
    if (latitude == null || longitude == null) return;
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final value = await _api.lookupCoordinates(latitude, longitude, confirmNearest: true);
      if (mounted) {
        setState(() {
          _result = value;
          _pendingLatitude = null;
          _pendingLongitude = null;
        });
      }
    } on HydroAiApiException catch (error) {
      if (mounted) setState(() => _error = error.message);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.colors;
    final ar = widget.lang == 'ar';
    final decision = _result?['decision'] as Map<String, dynamic>?;
    final evidence = _result?['evidence'] as Map<String, dynamic>?;
    final station = _result?['station'] as Map<String, dynamic>?;
    final match = _result?['match'] as Map<String, dynamic>?;
    final provenance = _result?['provenance'] as Map<String, dynamic>?;
    final candidate = _result?['candidate'] as Map<String, dynamic>?;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          ar
              ? 'بحث مرجعي في مصفوفة محطات تشيناي المرفقة. هذه البيانات منفصلة عن العرض التجريبي المصري.'
              : 'Lookup in the supplied Chennai station matrix. This source is separate from the Egypt demo.',
          style: TextStyle(color: c.muted, fontSize: 12, height: 1.5),
        ),
        const SizedBox(height: 12),
        Row(
          children: [
            Expanded(
              child: TextField(
                controller: _name,
                textInputAction: TextInputAction.search,
                onSubmitted: (_) => _lookup(),
                decoration: InputDecoration(
                  hintText: ar
                      ? 'اسم المحطة أو خط العرض، خط الطول'
                      : 'Station name or latitude, longitude',
                  isDense: true,
                  filled: true,
                  fillColor: c.panel2,
                  border: OutlineInputBorder(
                    borderRadius: BorderRadius.circular(10),
                    borderSide: BorderSide(color: c.stroke),
                  ),
                ),
                style: TextStyle(color: c.text, fontSize: 13),
              ),
            ),
            const SizedBox(width: 8),
            IconButton.filled(
              tooltip: ar ? 'بحث' : 'Search',
              onPressed: _loading ? null : _lookup,
              icon: _loading
                  ? SizedBox(
                      width: 18,
                      height: 18,
                      child: CircularProgressIndicator(strokeWidth: 2, color: c.accent),
                    )
                  : const Icon(Icons.search_rounded),
            ),
          ],
        ),
        if (_error != null) ...[
          const SizedBox(height: 10),
          Text(_error!, style: TextStyle(color: c.danger, fontSize: 12)),
        ],
        if (candidate != null) ...[
          const SizedBox(height: 12),
          Text(
            (ar ? 'المحطة الأقرب: ' : 'Nearest station candidate: ') +
                candidate['station']['id'].toString() +
                ' · ' + candidate['distanceMeters'].toString() + ' m',
            style: TextStyle(color: c.warn, fontSize: 12),
          ),
          const SizedBox(height: 6),
          Text(
            ar
                ? 'لم تُعرض توصية المحطة بعد. أكّد اختيار أقرب محطة للمتابعة.'
                : 'No station recommendation is shown yet. Confirm the nearest station to continue.',
            style: TextStyle(color: c.muted, fontSize: 11),
          ),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(
              onPressed: _loading ? null : _confirmNearest,
              child: Text(ar ? 'تأكيد المحطة الأقرب' : 'Confirm nearest station'),
            ),
          ),
        ],
        if (decision != null && station != null) ...[
          const SizedBox(height: 14),
          Container(
            padding: const EdgeInsets.all(14),
            decoration: BoxDecoration(
              color: c.panel2,
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: c.stroke),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(station['id'].toString() + ' · ' + decision['riskLevel'].toString(),
                    style: TextStyle(color: c.accent, fontWeight: FontWeight.w700)),
                if (match != null && match['method'] == 'nearest_coordinate')
                  Padding(
                    padding: const EdgeInsets.only(top: 5),
                    child: Text(
                      (ar ? 'أقرب محطة مرشحة؛ تحقق من المطابقة. المسافة: '
                          : 'Nearest station candidate; confirm match. Distance: ') +
                      match['distanceMeters'].toString() + ' m',
                      style: TextStyle(color: c.warn, fontSize: 11),
                    ),
                  ),
                const SizedBox(height: 7),
                Text(
                  (ar ? 'درجة الخطر' : 'Risk score') + ': ' + decision['riskScore'].toString() +
                  '   ·   ' + (ar ? 'إجهاد الضخ' : 'Pumping stress') + ': ' + decision['pumpingStress'].toString(),
                  style: TextStyle(color: c.text2, fontSize: 12),
                ),
                const SizedBox(height: 5),
                Text(
                  (ar ? 'خفض الضخ المسجل' : 'Recorded pumping reduction') + ': ' +
                  decision['recommendedPumpingReduction'].toString(),
                  style: TextStyle(color: c.text2, fontSize: 12),
                ),
                const SizedBox(height: 5),
                Text(
                  (ar ? 'التدخلات' : 'Interventions') + ': ' +
                  (decision['recommendedInterventions'] as List<dynamic>).join('; '),
                  style: TextStyle(color: c.text2, fontSize: 12, height: 1.45),
                ),
                if (evidence != null) ...[
                  const SizedBox(height: 7),
                  Text(
                    (ar ? 'الأدلة المسجلة' : 'Recorded evidence') + ': Urban influence ' +
                    evidence['Urban_Influence'].toString() + ', rainfall ' +
                    evidence['Annual_Rainfall'].toString() + ', water level mean ' +
                    evidence['Water_Level_Mean'].toString(),
                    style: TextStyle(color: c.faint, fontSize: 11, height: 1.4),
                  ),
                ],
                const SizedBox(height: 7),
                Text(
                  ar
                      ? 'توصية منقولة من المصفوفة المصدرية وليست تنبؤاً جديداً.'
                      : 'Recommendation copied from the source matrix; it is not a new model prediction.',
                  style: TextStyle(color: c.warn, fontSize: 11, height: 1.4),
                ),
                if (provenance != null)
                  Text(
                    'Source SHA-256: ' + provenance['datasetVersion'].toString(),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(color: c.faint, fontSize: 9),
                  ),
              ],
            ),
          ),
        ],
      ],
    );
  }
}
