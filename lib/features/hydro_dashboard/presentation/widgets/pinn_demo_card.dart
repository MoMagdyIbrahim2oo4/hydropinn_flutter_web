import 'package:flutter/material.dart';
import 'package:hydropinn_flutter_web/core/constants/app_colors.dart';
import 'package:hydropinn_flutter_web/features/hydro_dashboard/data/services/hydro_ai_api.dart';

class PinnDemoCard extends StatefulWidget {
  final HydroColors colors;
  final String lang;
  const PinnDemoCard({super.key, required this.colors, required this.lang});

  @override
  State<PinnDemoCard> createState() => _PinnDemoCardState();
}

class _PinnDemoCardState extends State<PinnDemoCard> {
  final _values = [0.5, 0.5, 0.5];
  String? _result;
  bool _loading = false;

  Future<void> _predict() async {
    setState(() { _loading = true; _result = null; });
    try {
      final data = await HydroAiApi().predictSynthetic(_values[0], _values[1], _values[2]);
      if (mounted) setState(() => _result = data['value'].toString());
    } on HydroAiApiException catch (e) {
      if (mounted) setState(() => _result = e.message);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final ar = widget.lang == 'ar';
    final c = widget.colors;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Text(ar ? 'اختبار اصطناعي بلا وحدات. لا يمثل منسوب المياه في مصر.'
          : 'Dimensionless synthetic test. Not a groundwater forecast for Egypt.',
          style: TextStyle(color: c.muted)),
      for (var i = 0; i < 3; i++) ...[
        Text('${['x', 'y', 't'][i]} = ${_values[i].toStringAsFixed(2)}',
            style: TextStyle(color: c.text)),
        Slider(value: _values[i], onChanged: _loading ? null : (v) {
          setState(() { _values[i] = v; _result = null; });
        }),
      ],
      ElevatedButton(onPressed: _loading ? null : _predict,
          child: Text(_loading ? '…' : (ar ? 'تشغيل الاختبار' : 'Run test'))),
      if (_result != null) SelectableText(_result!, style: TextStyle(color: c.text)),
    ]);
  }
}
