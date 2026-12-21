pipeline {
    agent {
        label 'docker-local'
    }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    stages {
        stage('Test, build and deploy') {
            steps {
                withCredentials([
                    string(credentialsId: 'jwt-issuer', variable: 'Jwt__Issuer'),
                    string(credentialsId: 'jwt-audience', variable: 'Jwt__Audience'),
                    string(credentialsId: 'jwt-key', variable: 'Jwt__Key')
                ]) {
                    bat 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\\deploy-local.ps1'
                }
            }
        }
    }

    post {
        always {
            archiveArtifacts artifacts: 'logs/task6c-deploy.log', allowEmptyArchive: true
        }
    }
}