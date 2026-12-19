import 'dart:convert';

import 'package:http/http.dart' as http;

class HydroAiApiException implements Exception {
  final String message;
  HydroAiApiException(this.message);
}

class HydroAiApi {
  static const _baseUrl = String.fromEnvironment(
    'HYDROPINN_API_URL',
    defaultValue: 'http://127.0.0.1:8080',
  );

  Future<Map<String, dynamic>> _post(String path, Map<String, dynamic> body) async {
    try {
      final response = await http.post(
        Uri.parse(_baseUrl + path),
        headers: const {'Content-Type': 'application/json'},
        body: jsonEncode(body),
      ).timeout(const Duration(seconds: 20));
      final decoded = jsonDecode(response.body);
      if (decoded is! Map<String, dynamic>) {
        throw HydroAiApiException('Invalid response from AI service');
      }
      if (response.statusCode < 200 || response.statusCode >= 300) {
        final error = decoded['error'];
        throw HydroAiApiException(error is Map<String, dynamic>
            ? (error['code'] ?? 'API_ERROR').toString() + ': ' +
                (error['message'] ?? 'Request failed').toString()
            : 'AI service returned HTTP ' + response.statusCode.toString());
      }
      return decoded;
    } on HydroAiApiException {
      rethrow;
    } catch (_) {
      throw HydroAiApiException(
        'Could not reach the AI service. Check that the backend is running.',
      );
    }
  }

  Future<Map<String, dynamic>> lookupStation(String stationName) =>
      _post('/api/v1/stations/decision-support:lookup', {
        'lookup': {'stationName': stationName},
        'includeEvidence': true,
      });

  Future<Map<String, dynamic>> lookupCoordinates(double latitude, double longitude,
          {bool confirmNearest = false}) =>
      _post('/api/v1/stations/decision-support:lookup', {
        'lookup': {'latitude': latitude, 'longitude': longitude},
        'confirmNearest': confirmNearest,
        'includeEvidence': true,
      });

  Future<Map<String, dynamic>> askAssistant(String question) =>
      _post('/api/v1/assistant/ask', {'question': question, 'topK': 4});

  Future<Map<String, dynamic>> predictSynthetic(double x, double y, double t) =>
      _post('/api/v1/pinn/demo:predict', {'x': x, 'y': y, 't': t});
}
