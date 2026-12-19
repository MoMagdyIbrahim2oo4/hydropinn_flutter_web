import 'package:flutter/material.dart';
import 'package:hydropinn_flutter_web/core/constants/app_colors.dart';
import 'package:hydropinn_flutter_web/features/hydro_dashboard/data/services/hydro_ai_api.dart';

class GroundwaterAssistantCard extends StatefulWidget {
  final HydroColors colors;
  final String lang;
  const GroundwaterAssistantCard({super.key, required this.colors, required this.lang});

  @override
  State<GroundwaterAssistantCard> createState() => _GroundwaterAssistantCardState();
}

class _GroundwaterAssistantCardState extends State<GroundwaterAssistantCard> {
  final _question = TextEditingController();
  final _api = HydroAiApi();
  Map<String, dynamic>? _result;
  String? _error;
  bool _loading = false;

  @override
  void dispose() {
    _question.dispose();
    super.dispose();
  }

  Future<void> _ask() async {
    if (_question.text.trim().isEmpty) return;
    setState(() {
      _loading = true;
      _error = null;
      _result = null;
    });
    try {
      final value = await _api.askAssistant(_question.text.trim());
      if (mounted) setState(() => _result = value);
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
    final sources = _result?['sources'] as List<dynamic>? ?? const [];
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          ar
              ? 'بحث مجاني في ملخصات المراجع. عند عدم تفعيل خدمة لغوية يعرض مقتطفات موثقة.'
              : 'Free source search. Without an LLM provider, the assistant returns attributed excerpts.',
          style: TextStyle(color: c.muted, fontSize: 12, height: 1.5),
        ),
        const SizedBox(height: 10),
        TextField(
          controller: _question,
          minLines: 1,
          maxLines: 3,
          onSubmitted: (_) => _ask(),
          decoration: InputDecoration(
            hintText: ar ? 'اسأل عن مصادر المياه الجوفية...' : 'Ask about groundwater sources...',
            filled: true,
            fillColor: c.panel2,
            border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
            suffixIcon: IconButton(
              onPressed: _loading ? null : _ask,
              icon: _loading
                  ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : Icon(Icons.send_rounded, color: c.accent),
            ),
          ),
          style: TextStyle(color: c.text, fontSize: 13),
        ),
        if (_error != null) ...[
          const SizedBox(height: 8),
          Text(_error!, style: TextStyle(color: c.danger, fontSize: 12)),
        ],
        if (_result != null) ...[
          const SizedBox(height: 12),
          if (_result!['status'] == 'extractive')
            Text(ar ? 'مقتطفات من المصادر' : 'Source excerpts',
                style: TextStyle(color: c.muted, fontSize: 11)),
          if (_result!['answer'] is String)
            SelectableText(_result!['answer'] as String,
                style: TextStyle(color: c.text2, fontSize: 13, height: 1.5))
          else
            Text(
              _result!['message']?.toString() ??
                  (ar ? 'لم تتوفر إجابة من المصادر المسترجعة.' : 'No generated answer is available from retrieved sources.'),
              style: TextStyle(color: c.muted, fontSize: 12),
            ),
          for (final item in sources)
            if (item is Map<String, dynamic>)
              Padding(
                padding: const EdgeInsets.only(top: 7),
                child: SelectableText(
                  '[' + item['id'].toString() + '] ' + item['title'].toString() +
                  '\n' + item['source_url'].toString(),
                  style: TextStyle(color: c.accent, fontSize: 10, height: 1.35),
                ),
              ),
        ],
      ],
    );
  }
}
