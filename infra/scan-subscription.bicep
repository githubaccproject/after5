targetScope = 'resourceGroup'
param topicName string
param appUrl string
@secure()
param scanWebhookSecret string
resource topic 'Microsoft.EventGrid/topics@2022-06-15' existing = { name: topicName }
resource subscription 'Microsoft.EventGrid/topics/eventSubscriptions@2022-06-15' = {
 parent: topic
 name: 'after5-scan-results'
 properties: {
  destination: {
   endpointType: 'WebHook'
   properties: {
    // The endpoint contains no secret; the secret is in a protected delivery header.
    #disable-next-line use-secure-value-for-secure-inputs
    endpointUrl: '${appUrl}/api/events/malware-scan'
    deliveryAttributeMappings: [
     { name: 'X-After5-Scan-Key', type: 'Static', properties: { value: scanWebhookSecret, isSecret: true } }
    ]
   }
  }
  filter: { includedEventTypes: ['Microsoft.Security.MalwareScanningResult'] }
  retryPolicy: { maxDeliveryAttempts: 15
 eventTimeToLiveInMinutes: 1440 }
 }
}
